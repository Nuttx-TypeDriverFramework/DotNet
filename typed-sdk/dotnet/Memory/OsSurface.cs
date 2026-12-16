using NuttX.Typed.Interop;
using SysNativeMemory = System.Runtime.InteropServices.NativeMemory;

namespace NuttX.Typed;

/// <summary>
/// Cross-family pixel surface backed by a fixed-address unmanaged <c>os_surface</c> descriptor.
/// Serializes descriptor reads, CPU mappings, and Fail-Closed disposal on <c>_gate</c>:
/// unmanaged descriptor storage is freed only when the underlying C release returns <see cref="OsStatusCode.Ok"/>.
/// </summary>
public sealed unsafe class OsSurface : IDisposable
{
    private const int StateAlive = 0;
    private const int StateDisposing = 1;
    private const int StateDisposed = 2;

    private enum MapKind : byte
    {
        Full = 0,
        Rect = 1,
        ReadOnly = 2
    }

    private readonly object _gate = new();
    private nint _ptr;
    private int _state;
    private int _inFlightPins;
    private readonly SurfaceOwnership _ownership;
    private readonly Func<nint, OsResult>? _customFree;
    private readonly object? _keepAlive;
    private readonly NativeBuffer? _pinnedBuffer;

    private OsSurface(
        nint ptr,
        SurfaceOwnership ownership,
        Func<nint, OsResult>? customFree,
        object? keepAlive,
        NativeBuffer? pinnedBuffer)
    {
        _ptr = ptr;
        _ownership = ownership;
        _customFree = customFree;
        _keepAlive = keepAlive;
        _pinnedBuffer = pinnedBuffer;
        _state = StateAlive;
    }

    public SurfaceOwnership Ownership => _ownership;

    public bool IsDisposed => Volatile.Read(ref _state) == StateDisposed;

    public ushort Width
    {
        get
        {
            lock (_gate)
            {
                return GetDescLocked()->Width;
            }
        }
    }

    public ushort Height
    {
        get
        {
            lock (_gate)
            {
                return GetDescLocked()->Height;
            }
        }
    }

    public uint StrideBytes
    {
        get
        {
            lock (_gate)
            {
                return GetDescLocked()->StrideBytes;
            }
        }
    }

    public uint SizeBytes
    {
        get
        {
            lock (_gate)
            {
                return GetDescLocked()->SizeBytes;
            }
        }
    }

    public PixelFormat Format
    {
        get
        {
            lock (_gate)
            {
                return GetDescLocked()->Format;
            }
        }
    }

    public bool IsMapped
    {
        get
        {
            lock (_gate)
            {
                return GetDescLocked()->MapState != 0;
            }
        }
    }

    public SurfaceDomain Domain
    {
        get
        {
            lock (_gate)
            {
                NativeSurfaceDesc* d = GetDescLocked();
                bool cpuDirty = d->CpuDirtyY0 < d->CpuDirtyY1;
                bool hwDirty = d->HwDirtyY0 < d->HwDirtyY1;
                return (SurfaceDomain)((cpuDirty ? 1 : 0) | (hwDirty ? 2 : 0));
            }
        }
    }

    internal bool TryPinNativePointer(out nint ptr)
        => TryPinNativePointer(out ptr, out _);

    internal bool TryPinNativePointer(out nint ptr, out bool disposed)
    {
        lock (_gate)
        {
            if (_state != StateAlive || _ptr == 0)
            {
                ptr = 0;
                disposed = true;
                return false;
            }

            if (_inFlightPins == int.MaxValue)
            {
                ptr = 0;
                disposed = false;
                return false;
            }

            _inFlightPins++;
            ptr = _ptr;
            disposed = false;
            return true;
        }
    }

    internal void UnpinNativePointer()
    {
        lock (_gate)
        {
            if (_inFlightPins > 0)
            {
                _inFlightPins--;
                if (_inFlightPins == 0)
                {
                    Monitor.PulseAll(_gate);
                }
            }
        }

        GC.KeepAlive(this);
    }

    internal bool TryQueryDisplayInUse(
        uint displayHandle,
        delegate*<uint, nint, byte> nativeFbInUse,
        out bool isMapped,
        out bool inUse,
        out bool isPinned)
    {
        lock (_gate)
        {
            if (nativeFbInUse == null || _state == StateDisposed || _ptr == 0)
            {
                isMapped = false;
                inUse = false;
                isPinned = false;
                return false;
            }

            isMapped = ((NativeSurfaceDesc*)_ptr)->MapState != 0;
            inUse = nativeFbInUse(displayHandle, _ptr) != 0;
            isPinned = _inFlightPins > 0 || _state == StateDisposing;
            GC.KeepAlive(_keepAlive);
            return true;
        }
    }

    public static OsResult TryWrapReadOnly(
        NativeBuffer buffer,
        OsSurfaceSpec spec,
        out OsSurface? surface,
        uint strideBytes = 0)
        => TryWrapReadOnlyBufferCore(buffer, spec, strideBytes, out surface, out _);

    public static OsSurface WrapReadOnly(NativeBuffer buffer, OsSurfaceSpec spec, uint strideBytes = 0)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        OsResult res = TryWrapReadOnlyBufferCore(buffer, spec, strideBytes, out OsSurface? surface, out bool bufferDisposed);
        if (bufferDisposed)
        {
            throw new ObjectDisposedException(nameof(NativeBuffer));
        }

        res.ThrowIfFailed("OsSurface.WrapReadOnly");
        return surface!;
    }

    private static OsResult TryWrapReadOnlyBufferCore(
        NativeBuffer buffer,
        OsSurfaceSpec spec,
        uint strideBytes,
        out OsSurface? surface,
        out bool bufferDisposed)
    {
        surface = null;
        bufferDisposed = false;
        if (buffer is null)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Core);
        }

        if (!buffer.TryPin(out nint addr, out bufferDisposed))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Core);
        }

        bool ownershipTransferred = false;
        try
        {
            OsResult res = TryWrapReadOnlyCore(
                addr,
                buffer.Length,
                spec,
                strideBytes,
                keepAlive: buffer,
                pinnedBuffer: buffer,
                out surface);
            if (res.IsOk)
            {
                ownershipTransferred = true;
            }

            return res;
        }
        finally
        {
            if (!ownershipTransferred)
            {
                buffer.Unpin();
            }
        }
    }

    public static OsResult TryWrapReadOnly(
        nint pinnedAddress,
        int length,
        OsSurfaceSpec spec,
        out OsSurface? surface,
        uint strideBytes = 0)
        => TryWrapReadOnlyCore(pinnedAddress, length, spec, strideBytes, keepAlive: null, pinnedBuffer: null, out surface);

    public static OsSurface WrapReadOnly(nint pinnedAddress, int length, OsSurfaceSpec spec, uint strideBytes = 0)
    {
        TryWrapReadOnly(pinnedAddress, length, spec, out OsSurface? surface, strideBytes)
            .ThrowIfFailed("OsSurface.WrapReadOnly");
        return surface!;
    }

    public OsResult TryMapCpu(SurfaceMapMode mode, out SurfaceCpuMap? map)
        => TryMapCpuCore(MapKind.Full, mode, rect: default, out map, out _);

    public SurfaceCpuMap MapCpu(SurfaceMapMode mode = SurfaceMapMode.ReadWrite)
        => MapCpuOrThrow(MapKind.Full, mode, rect: default, "OsSurface.MapCpu");

    public OsResult TryMapCpuRect(OsRect rect, out SurfaceCpuMap? map)
        => TryMapCpuCore(MapKind.Rect, SurfaceMapMode.ReadWrite, rect, out map, out _);

    public SurfaceCpuMap MapCpuRect(OsRect rect)
        => MapCpuOrThrow(MapKind.Rect, SurfaceMapMode.ReadWrite, rect, "OsSurface.MapCpuRect");

    public OsResult TryMapCpuReadOnly(out SurfaceCpuMap? map)
        => TryMapCpuCore(MapKind.ReadOnly, SurfaceMapMode.ReadWrite, rect: default, out map, out _);

    public SurfaceCpuMap MapCpuReadOnly()
        => MapCpuOrThrow(MapKind.ReadOnly, SurfaceMapMode.ReadWrite, rect: default, "OsSurface.MapCpuReadOnly");

    private SurfaceCpuMap MapCpuOrThrow(MapKind kind, SurfaceMapMode mode, OsRect rect, string operation)
    {
        OsResult res = TryMapCpuCore(kind, mode, rect, out SurfaceCpuMap? map, out bool disposed);
        if (disposed)
        {
            throw new ObjectDisposedException(nameof(OsSurface));
        }

        res.ThrowIfFailed(operation);
        return map!;
    }

    public OsResult TryDispose()
        => TryDisposeCore(waitIfPinned: false);

    public void Dispose()
    {
        _ = TryDisposeCore(waitIfPinned: true);
    }

    private OsResult TryDisposeCore(bool waitIfPinned)
    {
        NativeBuffer? bufferToUnpin = null;
        lock (_gate)
        {
            while (true)
            {
                if (_state == StateDisposed)
                {
                    return OsResult.Ok;
                }

                if (_state == StateDisposing)
                {
                    if (!waitIfPinned)
                    {
                        return OsResult.FromError(OsStatusCode.Busy, OsErrorDomain.Core);
                    }

                    Monitor.Wait(_gate);
                    continue;
                }

                if (!waitIfPinned && _inFlightPins > 0)
                {
                    return OsResult.FromError(OsStatusCode.Busy, OsErrorDomain.Core);
                }

                Volatile.Write(ref _state, StateDisposing);
                break;
            }

            bool finalized = false;
            try
            {
                while (_inFlightPins > 0)
                {
                    Monitor.Wait(_gate);
                }

                nint ptr = _ptr;
                if (ptr == 0)
                {
                    Volatile.Write(ref _state, StateDisposed);
                    bufferToUnpin = _pinnedBuffer;
                    finalized = true;
                    Monitor.PulseAll(_gate);
                }
                else
                {
                    OsResult res = _customFree is not null
                        ? _customFree(ptr)
                        : NativeSurface.Free(ptr);

                    if (res.IsFailed)
                    {
                        return res;
                    }

                    _ptr = 0;
                    Volatile.Write(ref _state, StateDisposed);
                    SysNativeMemory.Free((void*)ptr);
                    bufferToUnpin = _pinnedBuffer;
                    GC.KeepAlive(_keepAlive);
                    finalized = true;
                    Monitor.PulseAll(_gate);
                }
            }
            finally
            {
                if (!finalized)
                {
                    Volatile.Write(ref _state, StateAlive);
                    Monitor.PulseAll(_gate);
                }
            }
        }

        bufferToUnpin?.Unpin();
        return OsResult.Ok;
    }

    internal OsResult TryUnmapCpu(SurfaceCpuMap map, bool waitIfPinned)
    {
        lock (_gate)
        {
            if (map.IsUnmappedLocked)
            {
                return OsResult.Ok;
            }

            if (_state == StateDisposed || _ptr == 0)
            {
                map.MarkUnmappedLocked();
                return OsResult.Ok;
            }

            if (_inFlightPins > 0)
            {
                if (!waitIfPinned)
                {
                    return OsResult.FromError(OsStatusCode.Busy, OsErrorDomain.Core);
                }

                while (_inFlightPins > 0 && _state != StateDisposed && _ptr != 0)
                {
                    Monitor.Wait(_gate);
                }

                if (map.IsUnmappedLocked)
                {
                    return OsResult.Ok;
                }

                if (_state == StateDisposed || _ptr == 0)
                {
                    map.MarkUnmappedLocked();
                    return OsResult.Ok;
                }
            }

            OsResult res = NativeSurface.UnmapCpu(_ptr);
            if (res.IsFailed)
            {
                return res;
            }

            map.MarkUnmappedLocked();
            GC.KeepAlive(this);
            return OsResult.Ok;
        }
    }

    private static nint AllocNativeDescriptor()
    {
        nuint nativeSize = NativeSurface.GetSurfaceSize();
        nuint minSize = (nuint)sizeof(NativeSurfaceDesc);
        nuint allocBytes = nativeSize >= minSize ? nativeSize : minSize;
        return (nint)SysNativeMemory.AllocZeroed(allocBytes);
    }

    private static void FreeNativeDescriptor(nint ptr)
    {
        if (ptr != 0)
        {
            SysNativeMemory.Free((void*)ptr);
        }
    }

    internal static OsResult TryAllocateOwnedSurface(
        OsErrorDomain domain,
        uint deviceHandle,
        OsSurfaceSpec spec,
        MemoryAllocPolicy policy,
        delegate*<uint, OsSurfaceSpec*, uint, nint, OsResult> nativeAlloc,
        out OsSurface? surface)
    {
        surface = null;
        if (deviceHandle == 0u || spec.Width == 0 || spec.Height == 0 || nativeAlloc == null)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, domain);
        }

        var state = new AllocOwnedState
        {
            DeviceHandle = deviceHandle,
            Spec = spec,
            Policy = (uint)policy,
            NativeAlloc = nativeAlloc
        };

        return TryCreateCore(
            SurfaceOwnership.Owned,
            ref state,
            &InvokeAllocOwned,
            customFree: null,
            keepAlive: null,
            pinnedBuffer: null,
            out surface);
    }

    internal static OsResult TryCreateDisplayManaged(
        Func<nint, OsResult> initNative,
        Func<nint, OsResult> freeCallback,
        out OsSurface? surface,
        object? ownerKeepAlive = null)
        => TryCreateCore(SurfaceOwnership.DisplayManaged, initNative, freeCallback, ownerKeepAlive, pinnedBuffer: null, out surface);

    internal static OsResult TryWrapWritableSurface(
        OsErrorDomain domain,
        uint deviceHandle,
        NativeBuffer buffer,
        OsSurfaceSpec spec,
        uint strideBytes,
        delegate*<uint, byte*, uint, uint, OsSurfaceSpec*, nint, OsResult> nativeWrap,
        out OsSurface? surface)
        => TryWrapWritableSurface(domain, deviceHandle, buffer, spec, strideBytes, nativeWrap, out surface, out _);

    internal static OsResult TryWrapWritableSurface(
        OsErrorDomain domain,
        uint deviceHandle,
        NativeBuffer buffer,
        OsSurfaceSpec spec,
        uint strideBytes,
        delegate*<uint, byte*, uint, uint, OsSurfaceSpec*, nint, OsResult> nativeWrap,
        out OsSurface? surface,
        out bool bufferDisposed)
    {
        surface = null;
        bufferDisposed = false;
        if (buffer is null)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, domain);
        }

        if (!buffer.TryPin(out nint addr, out bufferDisposed))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, domain);
        }

        bool ownershipTransferred = false;
        try
        {
            OsResult res = TryWrapWritableSurfaceCore(
                domain,
                deviceHandle,
                addr,
                buffer.Length,
                spec,
                strideBytes,
                keepAlive: buffer,
                pinnedBuffer: buffer,
                nativeWrap,
                out surface);
            if (res.IsOk)
            {
                ownershipTransferred = true;
            }

            return res;
        }
        finally
        {
            if (!ownershipTransferred)
            {
                buffer.Unpin();
            }
        }
    }

    internal static OsResult TryWrapWritableSurface(
        OsErrorDomain domain,
        uint deviceHandle,
        nint pinnedAddress,
        int length,
        OsSurfaceSpec spec,
        uint strideBytes,
        object? keepAlive,
        delegate*<uint, byte*, uint, uint, OsSurfaceSpec*, nint, OsResult> nativeWrap,
        out OsSurface? surface)
        => TryWrapWritableSurfaceCore(
            domain,
            deviceHandle,
            pinnedAddress,
            length,
            spec,
            strideBytes,
            keepAlive,
            pinnedBuffer: null,
            nativeWrap,
            out surface);

    private static OsResult TryWrapWritableSurfaceCore(
        OsErrorDomain domain,
        uint deviceHandle,
        nint pinnedAddress,
        int length,
        OsSurfaceSpec spec,
        uint strideBytes,
        object? keepAlive,
        NativeBuffer? pinnedBuffer,
        delegate*<uint, byte*, uint, uint, OsSurfaceSpec*, nint, OsResult> nativeWrap,
        out OsSurface? surface)
    {
        surface = null;
        if (deviceHandle == 0u || pinnedAddress == 0 || length <= 0 || spec.Width == 0 || spec.Height == 0 || nativeWrap == null)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, domain);
        }

        uint effectiveStride = ComputeEffectiveStride(spec, strideBytes);
        if (effectiveStride == 0)
        {
            return OsResult.FromError(OsStatusCode.Unsupported, domain);
        }

        var state = new WritableWrapState
        {
            DeviceHandle = deviceHandle,
            PinnedAddress = (byte*)pinnedAddress,
            Length = (uint)length,
            EffectiveStride = effectiveStride,
            Spec = spec,
            NativeWrap = nativeWrap
        };

        return TryCreateCore(
            SurfaceOwnership.WrappedWritable,
            ref state,
            &InvokeWritableWrap,
            customFree: null,
            keepAlive: keepAlive,
            pinnedBuffer: pinnedBuffer,
            out surface);
    }

    private OsResult TryMapCpuCore(
        MapKind kind,
        SurfaceMapMode mode,
        OsRect rect,
        out SurfaceCpuMap? map,
        out bool disposed)
    {
        map = null;
        disposed = false;
        lock (_gate)
        {
            if (_state == StateDisposed || _ptr == 0)
            {
                disposed = true;
                return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Core);
            }

            if (_state == StateDisposing || _inFlightPins > 0)
            {
                return OsResult.FromError(OsStatusCode.Busy, OsErrorDomain.Core);
            }

            byte* cpuPtr = null;
            OsResult res = kind switch
            {
                MapKind.Full => NativeSurface.MapCpu(_ptr, (uint)mode, &cpuPtr),
                MapKind.Rect => NativeSurface.MapCpuRect(_ptr, rect, &cpuPtr),
                MapKind.ReadOnly => NativeSurface.MapCpuReadOnly(_ptr, &cpuPtr),
                _ => OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Core)
            };

            if (res.IsFailed)
            {
                return res;
            }

            try
            {
                NativeSurfaceDesc* desc = (NativeSurfaceDesc*)_ptr;
                if (desc->SizeBytes > int.MaxValue)
                {
                    _ = NativeSurface.UnmapCpu(_ptr);
                    return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Core);
                }

                map = new SurfaceCpuMap(
                    this,
                    (nint)cpuPtr,
                    desc->StrideBytes,
                    (int)desc->SizeBytes,
                    isReadOnly: kind == MapKind.ReadOnly);
                return OsResult.Ok;
            }
            catch
            {
                _ = NativeSurface.UnmapCpu(_ptr);
                throw;
            }
        }
    }

    private static OsResult TryCreateCore(
        SurfaceOwnership ownership,
        Func<nint, OsResult> initNative,
        Func<nint, OsResult>? customFree,
        object? keepAlive,
        NativeBuffer? pinnedBuffer,
        out OsSurface? surface)
        => TryCreateCore(
            ownership,
            ref initNative,
            &InvokeInitFunc,
            customFree,
            keepAlive,
            pinnedBuffer,
            out surface);

    private static OsResult TryCreateCore<TState>(
        SurfaceOwnership ownership,
        ref TState state,
        delegate*<nint, ref TState, OsResult> initNative,
        Func<nint, OsResult>? customFree,
        object? keepAlive,
        NativeBuffer? pinnedBuffer,
        out OsSurface? surface)
    {
        surface = null;
        nint ptr = AllocNativeDescriptor();
        bool nativeInitialized = false;
        try
        {
            OsResult res = initNative(ptr, ref state);
            if (res.IsFailed)
            {
                FreeNativeDescriptor(ptr);
                return res;
            }

            nativeInitialized = true;
            surface = new OsSurface(ptr, ownership, customFree, keepAlive, pinnedBuffer);
            return OsResult.Ok;
        }
        catch
        {
            if (nativeInitialized)
            {
                OsResult freeRes = customFree is not null
                    ? customFree(ptr)
                    : NativeSurface.Free(ptr);
                if (freeRes.IsOk || freeRes.Code == OsStatusCode.NotFound)
                {
                    FreeNativeDescriptor(ptr);
                }
            }
            else
            {
                FreeNativeDescriptor(ptr);
            }

            throw;
        }
    }

    private static OsResult TryWrapReadOnlyCore(
        nint pinnedAddress,
        int length,
        OsSurfaceSpec spec,
        uint strideBytes,
        object? keepAlive,
        NativeBuffer? pinnedBuffer,
        out OsSurface? surface)
    {
        surface = null;
        if (pinnedAddress == 0 || length <= 0 || spec.Width == 0 || spec.Height == 0)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Core);
        }

        uint effectiveStride = ComputeEffectiveStride(spec, strideBytes);
        if (effectiveStride == 0)
        {
            return OsResult.FromError(OsStatusCode.Unsupported, OsErrorDomain.Core);
        }

        var state = new ReadOnlyWrapState
        {
            PinnedAddress = (byte*)pinnedAddress,
            Length = (uint)length,
            EffectiveStride = effectiveStride,
            Spec = spec
        };

        return TryCreateCore(
            SurfaceOwnership.WrappedReadOnly,
            ref state,
            &InvokeReadOnlyWrap,
            customFree: null,
            keepAlive: keepAlive,
            pinnedBuffer: pinnedBuffer,
            out surface);
    }

    private static OsResult InvokeInitFunc(nint ptr, ref Func<nint, OsResult> initNative)
        => initNative(ptr);

    private static OsResult InvokeReadOnlyWrap(nint ptr, ref ReadOnlyWrapState s)
    {
        OsSurfaceSpec localSpec = s.Spec;
        return NativeSurface.WrapReadOnly(
            s.PinnedAddress,
            s.Length,
            s.EffectiveStride,
            &localSpec,
            ptr);
    }

    private static OsResult InvokeWritableWrap(nint ptr, ref WritableWrapState s)
    {
        OsSurfaceSpec localSpec = s.Spec;
        return s.NativeWrap(
            s.DeviceHandle,
            s.PinnedAddress,
            s.Length,
            s.EffectiveStride,
            &localSpec,
            ptr);
    }

    private static OsResult InvokeAllocOwned(nint ptr, ref AllocOwnedState s)
    {
        OsSurfaceSpec localSpec = s.Spec;
        return s.NativeAlloc(
            s.DeviceHandle,
            &localSpec,
            s.Policy,
            ptr);
    }

    private struct ReadOnlyWrapState
    {
        public byte* PinnedAddress;
        public uint Length;
        public uint EffectiveStride;
        public OsSurfaceSpec Spec;
    }

    private struct WritableWrapState
    {
        public uint DeviceHandle;
        public byte* PinnedAddress;
        public uint Length;
        public uint EffectiveStride;
        public OsSurfaceSpec Spec;
        public delegate*<uint, byte*, uint, uint, OsSurfaceSpec*, nint, OsResult> NativeWrap;
    }

    private struct AllocOwnedState
    {
        public uint DeviceHandle;
        public OsSurfaceSpec Spec;
        public uint Policy;
        public delegate*<uint, OsSurfaceSpec*, uint, nint, OsResult> NativeAlloc;
    }

    private static uint ComputeEffectiveStride(OsSurfaceSpec spec, uint strideBytes)
    {
        if (strideBytes != 0 || spec.Width == 0)
        {
            return strideBytes;
        }

        uint bpp = spec.Format.BytesPerPixel();
        return bpp > 0 ? (uint)spec.Width * bpp : 0u;
    }

    private NativeSurfaceDesc* GetDescLocked()
    {
        if (_state != StateAlive || _ptr == 0)
        {
            throw new ObjectDisposedException(nameof(OsSurface));
        }

        return (NativeSurfaceDesc*)_ptr;
    }
}
