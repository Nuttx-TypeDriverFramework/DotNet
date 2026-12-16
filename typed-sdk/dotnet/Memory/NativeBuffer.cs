using System.Runtime.CompilerServices;
using NativeDma = NuttX.Typed.Interop.NativeMemory;

namespace NuttX.Typed;

/// <summary>
/// Exclusively owns a cache-line-isolated DMA buffer allocated via <c>os_dma_alloc</c>
/// or <c>os_dma_alloc_from_heap</c>.
/// </summary>
public sealed unsafe class NativeBuffer : IDisposable
{
    private const int StateOpen = 0;
    private const int StateDisposing = 1;
    private const int StateDisposed = 2;

    private readonly object _pinGate = new();
    private nint _cpuAddress;
    private int _state;
    private int _pinCount;
    private readonly nuint _dmaAddress;
    private readonly int _length;
    private readonly string? _heapName;

    internal NativeBuffer(nint cpuAddress, nuint dmaAddress, int length, string? heapName)
    {
        _cpuAddress = cpuAddress;
        _state = cpuAddress != 0 ? StateOpen : StateDisposed;
        _dmaAddress = dmaAddress;
        _length = length;
        _heapName = heapName;
    }

    ~NativeBuffer()
    {
        _ = ReleaseNative(fromFinalizer: true, waitIfDisposing: false);
    }

    public nint CpuAddress => Volatile.Read(ref _state) == StateOpen ? Volatile.Read(ref _cpuAddress) : 0;

    public nuint DmaAddress => Volatile.Read(ref _state) == StateOpen ? _dmaAddress : 0;

    public int Length => _length;

    public string? HeapName => _heapName;

    public bool IsDisposed => Volatile.Read(ref _state) == StateDisposed;

    public Span<byte> AsSpan()
    {
        nint addr = GetAddressOrThrow();
        return new Span<byte>((void*)addr, _length);
    }

    public ReadOnlySpan<byte> AsReadOnlySpan()
    {
        nint addr = GetAddressOrThrow();
        return new ReadOnlySpan<byte>((void*)addr, _length);
    }

    public Span<T> AsSpan<T>() where T : unmanaged
    {
        nint addr = GetAddressOrThrow();
        int elementSize = Unsafe.SizeOf<T>();
        nuint align = AlignOf<T>();
        if (align > 1 && ((nuint)addr % align) != 0)
        {
            throw new InvalidOperationException(
                $"NativeBuffer address 0x{(nuint)addr:X} is not aligned to {align} bytes for {typeof(T).Name}.");
        }

        return new Span<T>((void*)addr, _length / elementSize);
    }

    public OsResult TrySyncCache(DmaSyncOp op)
        => TrySyncCacheCore(op, out _);

    public void CleanCache()
        => SyncCacheOrThrow(DmaSyncOp.Clean, "NativeBuffer.CleanCache");

    public void InvalidateCache()
        => SyncCacheOrThrow(DmaSyncOp.Invalidate, "NativeBuffer.InvalidateCache");

    public void CleanInvalidateCache()
        => SyncCacheOrThrow(DmaSyncOp.CleanInvalidate, "NativeBuffer.CleanInvalidateCache");

    private void SyncCacheOrThrow(DmaSyncOp op, string operation)
    {
        OsResult res = TrySyncCacheCore(op, out bool disposed);
        if (disposed)
        {
            throw new ObjectDisposedException(nameof(NativeBuffer));
        }

        res.ThrowIfFailed(operation);
    }

    private OsResult TrySyncCacheCore(DmaSyncOp op, out bool disposed)
    {
        if (!TryPinCore(out nint addr, out disposed))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Memory);
        }

        try
        {
            OsResult res = NativeDma.SyncRange((nuint)addr, (nuint)_length, (uint)op);
            GC.KeepAlive(this);
            return res;
        }
        finally
        {
            Unpin();
        }
    }

    /// <summary>
    /// Fail-Closed disposal: returns <see cref="OsStatusCode.Busy"/> if an active DMA
    /// operation currently pins this buffer; otherwise frees the native DMA allocation.
    /// </summary>
    public OsResult TryDispose()
        => ReleaseNative(fromFinalizer: false, waitIfDisposing: false);

    public void Dispose()
    {
        _ = ReleaseNative(fromFinalizer: false, waitIfDisposing: true);
    }

    internal bool TryPin() => TryPin(out _);

    internal bool TryPin(out nint cpuAddress)
        => TryPinCore(out cpuAddress, out _);

    internal bool TryPin(out nint cpuAddress, out bool disposed)
        => TryPinCore(out cpuAddress, out disposed);

    private bool TryPinCore(out nint cpuAddress, out bool disposed)
    {
        lock (_pinGate)
        {
            if (_state != StateOpen || _cpuAddress == 0)
            {
                cpuAddress = 0;
                disposed = true;
                return false;
            }

            if (_pinCount == int.MaxValue)
            {
                cpuAddress = 0;
                disposed = false;
                return false;
            }

            _pinCount++;
            cpuAddress = _cpuAddress;
            disposed = false;
            return true;
        }
    }

    internal void Unpin()
    {
        lock (_pinGate)
        {
            if (_pinCount > 0)
            {
                _pinCount--;
            }
        }
    }

    internal nint GetAddressOrThrow()
    {
        if (Volatile.Read(ref _state) != StateOpen)
        {
            throw new ObjectDisposedException(nameof(NativeBuffer));
        }

        nint addr = Volatile.Read(ref _cpuAddress);
        if (addr == 0)
        {
            throw new ObjectDisposedException(nameof(NativeBuffer));
        }

        return addr;
    }

    private OsResult ReleaseNative(bool fromFinalizer, bool waitIfDisposing)
    {
        nint addr;
        lock (_pinGate)
        {
            while (_state == StateDisposing && waitIfDisposing)
            {
                Monitor.Wait(_pinGate);
            }

            if (_state == StateDisposed)
            {
                if (!fromFinalizer)
                {
                    GC.SuppressFinalize(this);
                }

                return OsResult.Ok;
            }

            if (_state == StateDisposing || _pinCount > 0)
            {
                return OsResult.FromError(OsStatusCode.Busy, OsErrorDomain.Memory);
            }

            addr = _cpuAddress;
            if (addr == 0)
            {
                Volatile.Write(ref _state, StateDisposed);
                Monitor.PulseAll(_pinGate);
                if (!fromFinalizer)
                {
                    GC.SuppressFinalize(this);
                }

                return OsResult.Ok;
            }

            Volatile.Write(ref _state, StateDisposing);
        }

        bool disposed = false;
        try
        {
            OsResult freeRes = NativeDma.Free((byte*)addr);
            if (freeRes.IsOk || freeRes.Code == OsStatusCode.NotFound)
            {
                lock (_pinGate)
                {
                    Volatile.Write(ref _cpuAddress, 0);
                    Volatile.Write(ref _state, StateDisposed);
                    Monitor.PulseAll(_pinGate);
                }

                disposed = true;
                if (!fromFinalizer)
                {
                    GC.SuppressFinalize(this);
                }
            }

            return freeRes;
        }
        finally
        {
            if (!disposed)
            {
                lock (_pinGate)
                {
                    if (_state == StateDisposing)
                    {
                        Volatile.Write(ref _state, StateOpen);
                        Monitor.PulseAll(_pinGate);
                    }
                }
            }
        }
    }

    private readonly struct AlignHelper<T>(byte pad, T value) where T : unmanaged
    {
        public readonly byte Pad = pad;
        public readonly T Value = value;
    }

    internal static nuint AlignOf<T>() where T : unmanaged
    {
        nuint align = (nuint)(Unsafe.SizeOf<AlignHelper<T>>() - Unsafe.SizeOf<T>());
        return align == 0 ? 1 : align;
    }
}
