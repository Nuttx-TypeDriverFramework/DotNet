using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

[Flags]
public enum MtdCapabilities : uint
{
    None = 0u,
    Xip = 1u << 0,
    NoErase = 1u << 1
}

/// <summary>
/// Blittable static MTD geometry snapshot mirroring C <c>os_mtd_info</c>
/// across 32-bit (32 B) and 64-bit (40 B) ABIs.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct MtdInfo : IEquatable<MtdInfo>
{
    public readonly ulong TotalBytes;
    public readonly uint EraseSize;
    public readonly uint PageSize;
    public readonly uint JedecId;
    public readonly nuint XipBase;
    public readonly MtdCapabilities Capabilities;

    public bool Equals(MtdInfo other)
        => TotalBytes == other.TotalBytes
           && EraseSize == other.EraseSize
           && PageSize == other.PageSize
           && JedecId == other.JedecId
           && XipBase == other.XipBase
           && Capabilities == other.Capabilities;

    public override bool Equals(object? obj) => obj is MtdInfo other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(TotalBytes, EraseSize, PageSize, JedecId, XipBase, Capabilities);

    public static bool operator ==(MtdInfo left, MtdInfo right) => left.Equals(right);

    public static bool operator !=(MtdInfo left, MtdInfo right) => !left.Equals(right);

    public override string ToString()
        => $"MtdInfo(Total={TotalBytes}B, Erase={EraseSize}B, Page={PageSize}B, Jedec=0x{JedecId:X6}, Caps={Capabilities})";
}

/// <summary>
/// Exact 32-byte blittable dynamic MTD telemetry snapshot mirroring C <c>os_mtd_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct MtdState : IEquatable<MtdState>
{
    public readonly ulong ReadBytes;
    public readonly ulong WriteBytes;
    public readonly ulong EraseBytes;
    public readonly uint ErrorCount;
    private readonly byte _xipActive;

    public bool XipActive => _xipActive != 0;

    public bool Equals(MtdState other)
        => ReadBytes == other.ReadBytes
           && WriteBytes == other.WriteBytes
           && EraseBytes == other.EraseBytes
           && ErrorCount == other.ErrorCount
           && _xipActive == other._xipActive;

    public override bool Equals(object? obj) => obj is MtdState other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(ReadBytes, WriteBytes, EraseBytes, ErrorCount, _xipActive);

    public static bool operator ==(MtdState left, MtdState right) => left.Equals(right);

    public static bool operator !=(MtdState left, MtdState right) => !left.Equals(right);

    public override string ToString()
        => $"MtdState(Read={ReadBytes}B, Write={WriteBytes}B, Erase={EraseBytes}B, Xip={XipActive}, Errors={ErrorCount})";
}

/// <summary>
/// Scoped memory-mapped Execute-In-Place (XIP) view over an <see cref="MtdDevice"/>.
/// Always dispose this view (for example via <c>using</c>) to call <c>os_mtd_xip_exit</c>
/// before performing indirect read, write, or erase operations on the device.
/// Enforces a lock-protected 3-state machine (<c>0=Alive, 1=Disposing, 2=Disposed</c>)
/// and device-driven invalidation to prevent BusFault on stale XIP dereferences.
/// </summary>
public sealed unsafe class MtdXipView : IDisposable
{
    private const int StateAlive = 0;
    private const int StateDisposing = 1;
    private const int StateDisposed = 2;

    private readonly object _stateLock = new();
    private readonly MtdDevice _device;
    private readonly byte* _base;
    private readonly nuint _busAddress;
    private readonly ulong _sizeBytes;
    private readonly bool _executable;
    private int _state;

    internal MtdXipView(
        MtdDevice device,
        byte* basePtr,
        nuint busAddress,
        ulong sizeBytes,
        bool executable)
    {
        _device = device;
        _base = basePtr;
        _busAddress = busAddress;
        _sizeBytes = sizeBytes;
        _executable = executable;
        _state = StateAlive;
    }

    public nint BaseAddress
    {
        get
        {
            EnsureAlive();
            return (nint)_base;
        }
    }

    public nuint BusAddress => _busAddress;

    public ulong SizeBytes => _sizeBytes;

    public bool Executable => _executable;

    public bool IsDisposed => Volatile.Read(ref _state) == StateDisposed || _device.IsDisposed;

    public ReadOnlySpan<byte> AsReadOnlySpan()
    {
        EnsureAlive();

        if (_sizeBytes == 0UL)
        {
            return ReadOnlySpan<byte>.Empty;
        }

        if (_base == null)
        {
            throw new InvalidOperationException("MTD XIP view has a null base address.");
        }

        if (_sizeBytes > int.MaxValue)
        {
            throw new OverflowException(
                $"XIP region size ({_sizeBytes} bytes) exceeds ReadOnlySpan<byte> capacity; use AsReadOnlySpan(offset, length).");
        }

        return new ReadOnlySpan<byte>(_base, (int)_sizeBytes);
    }

    public ReadOnlySpan<byte> AsReadOnlySpan(ulong offset, int length)
    {
        EnsureAlive();

        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (offset > _sizeBytes || (ulong)length > _sizeBytes - offset)
        {
            throw new ArgumentOutOfRangeException(nameof(length), "Requested slice exceeds the XIP mapped region.");
        }

        if (length == 0)
        {
            return ReadOnlySpan<byte>.Empty;
        }

        if (_base == null)
        {
            throw new InvalidOperationException("MTD XIP view has a null base address.");
        }

        nuint nativeOffset = checked((nuint)offset);
        return new ReadOnlySpan<byte>(_base + nativeOffset, length);
    }

    public OsResult TryDispose()
    {
        lock (_stateLock)
        {
            if (_state == StateDisposed)
            {
                return OsResult.Ok;
            }

            if (_state == StateDisposing)
            {
                return OsResult.FromError(OsStatusCode.Busy, OsErrorDomain.Storage);
            }

            if (_device.IsDisposed)
            {
                Volatile.Write(ref _state, StateDisposed);
                return OsResult.Ok;
            }

            Volatile.Write(ref _state, StateDisposing);
        }

        bool finalized = false;
        try
        {
            OsResult res = _device.TryExitXip(this);
            if (res.IsOk)
            {
                lock (_stateLock)
                {
                    Volatile.Write(ref _state, StateDisposed);
                }

                finalized = true;
                return OsResult.Ok;
            }

            lock (_stateLock)
            {
                if (_state == StateDisposed || _device.IsDisposed)
                {
                    Volatile.Write(ref _state, StateDisposed);
                    finalized = true;
                    return OsResult.Ok;
                }

                Volatile.Write(ref _state, StateAlive);
                finalized = true;
            }

            return res;
        }
        finally
        {
            if (!finalized)
            {
                lock (_stateLock)
                {
                    if (_state == StateDisposing)
                    {
                        Volatile.Write(ref _state, _device.IsDisposed ? StateDisposed : StateAlive);
                    }
                }
            }
        }
    }

    public void Dispose()
    {
        _ = TryDispose();
    }

    internal void InvalidateFromDevice()
    {
        lock (_stateLock)
        {
            Volatile.Write(ref _state, StateDisposed);
        }
    }

    private void EnsureAlive()
    {
        if (Volatile.Read(ref _state) != StateAlive || _device.RawHandle == 0u)
        {
            throw new ObjectDisposedException(nameof(MtdXipView));
        }
    }
}

/// <summary>
/// Managed wrapper for a NuttX Typed Memory Technology Device (<c>os_mtd</c>),
/// such as NOR Flash, QSPI/OSPI Flash, FRAM, or EEPROM.
/// </summary>
public sealed unsafe class MtdDevice : TypedDeviceBase
{
    private readonly object _xipLock = new();
    private MtdXipView? _activeXipView;
    private ulong _xipGen;
    private bool _closed;

    private MtdDevice(uint handle)
        : base(handle)
    {
    }

    public static OsResult TryOpen(string path, out MtdDevice? device)
        => DeviceOpenHelper.TryOpenPath(
            path,
            OsErrorDomain.Storage,
            &NativeMtd.OpenPath,
            &NativeMtd.Close,
            static h => new MtdDevice(h),
            out device);

    public static MtdDevice Open(string path)
        => DeviceOpenHelper.OpenPath(
            path,
            OsErrorDomain.Storage,
            &NativeMtd.OpenPath,
            &NativeMtd.Close,
            static h => new MtdDevice(h));

    public static OsResult TryOpenAlias(string alias, out MtdDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(
            alias,
            optional,
            OsErrorDomain.Storage,
            &NativeMtd.Open,
            &NativeMtd.Close,
            static h => new MtdDevice(h),
            out device);

    public static MtdDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(
            alias,
            OsErrorDomain.Storage,
            &NativeMtd.Open,
            &NativeMtd.Close,
            static h => new MtdDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out MtdDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(
            descriptor,
            OsFamilyKind.Mtd,
            OsErrorDomain.Storage,
            &NativeMtd.OpenDevice,
            &NativeMtd.Close,
            static h => new MtdDevice(h),
            out device);

    public static MtdDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(
            descriptor,
            OsFamilyKind.Mtd,
            OsErrorDomain.Storage,
            &NativeMtd.OpenDevice,
            &NativeMtd.Close,
            static h => new MtdDevice(h));

    public OsResult TryGetInfo(out MtdInfo info)
        => TryQueryNative(OsErrorDomain.Storage, &NativeMtd.GetInfo, out info);

    public MtdInfo GetInfo()
        => QueryNative<MtdInfo>(&NativeMtd.GetInfo, "MtdDevice.GetInfo");

    public OsResult TryGetState(out MtdState state)
        => TryQueryNative(OsErrorDomain.Storage, &NativeMtd.GetState, out state);

    public MtdState GetState()
        => QueryNative<MtdState>(&NativeMtd.GetState, "MtdDevice.GetState");

    public OsResult TryRead(ulong offset, Span<byte> destination, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Storage);
        }

        fixed (byte* bufPtr = destination)
        {
            return NativeMtd.Read(handle, offset, bufPtr, (uint)destination.Length, deadline);
        }
    }

    public OsResult TryRead(ulong offset, Span<byte> destination)
        => TryRead(offset, destination, OsDeadline.Infinite);

    public void Read(ulong offset, Span<byte> destination, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryRead(offset, destination, deadline).ThrowIfFailed("MtdDevice.Read");
    }

    public void Read(ulong offset, Span<byte> destination) => Read(offset, destination, OsDeadline.Infinite);

    public OsResult TryWrite(ulong offset, ReadOnlySpan<byte> data, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Storage);
        }

        fixed (byte* bufPtr = data)
        {
            return NativeMtd.Write(handle, offset, bufPtr, (uint)data.Length, deadline);
        }
    }

    public OsResult TryWrite(ulong offset, ReadOnlySpan<byte> data)
        => TryWrite(offset, data, OsDeadline.Infinite);

    public void Write(ulong offset, ReadOnlySpan<byte> data, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryWrite(offset, data, deadline).ThrowIfFailed("MtdDevice.Write");
    }

    public void Write(ulong offset, ReadOnlySpan<byte> data) => Write(offset, data, OsDeadline.Infinite);

    public OsResult TryErase(ulong offset, ulong length, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Storage);
        }

        return NativeMtd.Erase(handle, offset, length, deadline);
    }

    public OsResult TryErase(ulong offset, ulong length)
        => TryErase(offset, length, OsDeadline.Infinite);

    public void Erase(ulong offset, ulong length, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryErase(offset, length, deadline).ThrowIfFailed("MtdDevice.Erase");
    }

    public void Erase(ulong offset, ulong length) => Erase(offset, length, OsDeadline.Infinite);

    public OsResult TryEnterXip(OsDeadline deadline, out MtdXipView? view)
    {
        view = null;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Storage);
        }

        NativeMtdXipView raw = default;
        OsResult res = NativeMtd.XipEnter(handle, &raw, deadline);
        if (res.IsFailed)
        {
            return res;
        }

        bool rollback = false;
        bool closing = false;
        OsResult stateFailure = OsResult.Ok;
        MtdXipView? created = null;
        MtdXipView? replaced = null;
        try
        {
            lock (_xipLock)
            {
                if (_closed || IsClosing || RawHandle == 0u)
                {
                    rollback = true;
                    closing = IsClosing;
                }
                else
                {
                    MtdState st = default;
                    OsResult stRes = NativeMtd.GetState(handle, &st);
                    if (stRes.IsFailed)
                    {
                        stateFailure = stRes;
                    }
                    else if (!st.XipActive)
                    {
                        stateFailure = OsResult.FromError(OsStatusCode.Cancelled, OsErrorDomain.Storage);
                    }
                    else
                    {
                        created = new MtdXipView(this, raw.Base, raw.BusAddr, raw.SizeBytes, raw.Executable != 0);
                        replaced = _activeXipView;
                        _activeXipView = created;
                        _xipGen++;
                    }
                }
            }
        }
        catch
        {
            _ = NativeMtd.XipExit(handle);
            throw;
        }

        if (rollback)
        {
            _ = NativeMtd.XipExit(handle);
            return closing
                ? OsResult.FromError(OsStatusCode.Busy, OsErrorDomain.Storage)
                : DeviceOpenHelper.DisposedResult(OsErrorDomain.Storage);
        }

        if (stateFailure.IsFailed)
        {
            return stateFailure;
        }

        replaced?.InvalidateFromDevice();
        view = created;
        return OsResult.Ok;
    }

    public OsResult TryEnterXip(out MtdXipView? view)
        => TryEnterXip(OsDeadline.Infinite, out view);

    public MtdXipView EnterXip(OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryEnterXip(deadline, out MtdXipView? view).ThrowIfFailed("MtdDevice.EnterXip");
        return view!;
    }

    public MtdXipView EnterXip() => EnterXip(OsDeadline.Infinite);

    public OsResult TryExitXip()
        => TryExitXip(expectedView: null);

    internal OsResult TryExitXip(MtdXipView? expectedView)
    {
        uint handle;
        ulong gen = 0UL;
        bool staleView = false;
        lock (_xipLock)
        {
            if (expectedView is not null && !ReferenceEquals(_activeXipView, expectedView))
            {
                staleView = true;
                handle = 0u;
            }
            else if (IsClosing)
            {
                return OsResult.FromError(OsStatusCode.Busy, OsErrorDomain.Storage);
            }
            else if (_closed || !TryGetHandle(out handle))
            {
                return DeviceOpenHelper.DisposedResult(OsErrorDomain.Storage);
            }
            else
            {
                gen = _xipGen;
            }
        }

        if (staleView)
        {
            expectedView!.InvalidateFromDevice();
            return OsResult.Ok;
        }

        OsResult res = NativeMtd.XipExit(handle);
        if (res.IsOk)
        {
            MtdXipView? toInvalidate = null;
            lock (_xipLock)
            {
                if (_xipGen == gen)
                {
                    if (expectedView is null || ReferenceEquals(_activeXipView, expectedView))
                    {
                        toInvalidate = _activeXipView;
                        _activeXipView = null;
                        _xipGen++;
                    }
                }
                else if (_activeXipView is not null)
                {
                    MtdState st = default;
                    OsResult stRes = NativeMtd.GetState(handle, &st);
                    if (stRes.IsOk && !st.XipActive)
                    {
                        toInvalidate = _activeXipView;
                        _activeXipView = null;
                        _xipGen++;
                    }
                }
            }

            toInvalidate?.InvalidateFromDevice();
        }

        return res;
    }

    public void ExitXip()
    {
        _ = GetHandleOrThrow();
        TryExitXip().ThrowIfFailed("MtdDevice.ExitXip");
    }

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
    {
        OsResult res = NativeMtd.Close(handle, deadline);
        if (res.IsOk)
        {
            MtdXipView? active;
            lock (_xipLock)
            {
                _closed = true;
                active = _activeXipView;
                _activeXipView = null;
                _xipGen++;
            }

            active?.InvalidateFromDevice();
        }

        return res;
    }
}
