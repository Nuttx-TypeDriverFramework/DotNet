using System.Buffers;
using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

public enum DisplayPowerState : uint
{
    Off = 0,
    Standby = 1,
    On = 2
}

[Flags]
public enum DisplayCapabilities : uint
{
    None = 0,
    HwScanout = 1u << 0,
    Vsync = 1u << 1,
    DirtyRect = 1u << 2,
    Backlight = 1u << 3,
    BacklightDimming = 1u << 4,
    Overlay = 1u << 5,
    ColorKey = 1u << 6
}

public enum DisplayBlendMode : uint
{
    PixelAlpha = 0,
    PixelTimesConstAlpha = 1,
    ConstAlpha = 2
}

public enum DisplayPresentMode : uint
{
    Sync = 0,
    Async = 1
}

[Flags]
public enum DisplayEventMask : uint
{
    None = 0,
    Vsync = 1u << 0,
    ReloadDone = 1u << 1,
    Underrun = 1u << 2,
    Error = 1u << 3,
    All = Vsync | ReloadDone | Underrun | Error
}

/// <summary>
/// Declarative per-layer update descriptor for <see cref="DisplayDevice.Commit"/>.
/// </summary>
public struct DisplayLayerConfig
{
    public byte LayerIndex;
    public OsSurface? Surface;
    public OsRect Destination;
    public DisplayBlendMode BlendMode;
    public byte Opacity;
    public bool ColorKeyEnable;
    public uint ColorKeyRgb888;
    public ReadOnlyMemory<OsRect> DirtyRects;

    public override readonly string ToString()
        => $"DisplayLayerConfig(Layer={LayerIndex}, Dst={Destination}, Blend={BlendMode}, Opacity={Opacity}, DirtyRects={DirtyRects.Length})";
}

/// <summary>
/// Immutable panel geometry and capabilities snapshot mirroring C <c>os_display_info</c> (28 B).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct DisplayInfo : IEquatable<DisplayInfo>
{
    public readonly ushort Width;
    public readonly ushort Height;
    public readonly uint RefreshMillihertz;
    public readonly uint PixelClockHz;
    public readonly PixelFormat DefaultFormat;
    public readonly uint SupportedFormatsMask;
    public readonly DisplayCapabilities Capabilities;
    public readonly ushort FramebufferAlignBytes;
    public readonly byte MaxLayers;

    public bool SupportsFormat(PixelFormat format)
        => format != PixelFormat.None
           && (uint)format < 32u
           && (SupportedFormatsMask & (1u << (int)format)) != 0u;

    public bool Equals(DisplayInfo other)
        => Width == other.Width
           && Height == other.Height
           && RefreshMillihertz == other.RefreshMillihertz
           && PixelClockHz == other.PixelClockHz
           && DefaultFormat == other.DefaultFormat
           && SupportedFormatsMask == other.SupportedFormatsMask
           && Capabilities == other.Capabilities
           && FramebufferAlignBytes == other.FramebufferAlignBytes
           && MaxLayers == other.MaxLayers;

    public override bool Equals(object? obj) => obj is DisplayInfo other && Equals(other);

    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(Width);
        hash.Add(Height);
        hash.Add(RefreshMillihertz);
        hash.Add(PixelClockHz);
        hash.Add(DefaultFormat);
        hash.Add(SupportedFormatsMask);
        hash.Add(Capabilities);
        hash.Add(FramebufferAlignBytes);
        hash.Add(MaxLayers);
        return hash.ToHashCode();
    }

    public static bool operator ==(DisplayInfo left, DisplayInfo right) => left.Equals(right);

    public static bool operator !=(DisplayInfo left, DisplayInfo right) => !left.Equals(right);

    public override string ToString()
        => $"DisplayInfo({Width}x{Height}, {DefaultFormat}, MaxLayers={MaxLayers})";
}

/// <summary>
/// Dynamic display runtime state and counters snapshot mirroring C <c>os_display_state</c> (48 B).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct DisplayState : IEquatable<DisplayState>
{
    public readonly DisplayPowerState Power;
    public readonly uint BrightnessPpm;
    public readonly uint ActiveLayersMask;
    private readonly byte _flipPending;
    public readonly ulong FrameCount;
    public readonly ulong VsyncCount;
    public readonly uint UnderrunCount;
    public readonly uint TxErrorCount;
    public readonly uint PresentDrops;

    public bool FlipPending => _flipPending != 0;

    public bool Equals(DisplayState other)
        => Power == other.Power
           && BrightnessPpm == other.BrightnessPpm
           && ActiveLayersMask == other.ActiveLayersMask
           && _flipPending == other._flipPending
           && FrameCount == other.FrameCount
           && VsyncCount == other.VsyncCount
           && UnderrunCount == other.UnderrunCount
           && TxErrorCount == other.TxErrorCount
           && PresentDrops == other.PresentDrops;

    public override bool Equals(object? obj) => obj is DisplayState other && Equals(other);

    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(Power);
        hash.Add(BrightnessPpm);
        hash.Add(ActiveLayersMask);
        hash.Add(_flipPending);
        hash.Add(FrameCount);
        hash.Add(VsyncCount);
        hash.Add(UnderrunCount);
        hash.Add(TxErrorCount);
        hash.Add(PresentDrops);
        return hash.ToHashCode();
    }

    public static bool operator ==(DisplayState left, DisplayState right) => left.Equals(right);

    public static bool operator !=(DisplayState left, DisplayState right) => !left.Equals(right);

    public override string ToString()
        => $"DisplayState(Power={Power}, Frames={FrameCount}, Vsync={VsyncCount}, ActiveLayers=0x{ActiveLayersMask:X})";
}

/// <summary>
/// Exclusive typed display controller session wrapping C <c>os_display</c>.
/// Tracks all <see cref="SurfaceOwnership.DisplayManaged"/> framebuffers allocated on this display
/// and releases them before closing the native display handle (Fail-Closed on <c>OS_BUSY</c>).
/// </summary>
public sealed unsafe class DisplayDevice : TypedDeviceBase
{
    public const byte MaxLayersAbi = 32;
    public const uint BrightnessMaxPpm = 1_000_000u;
    private const int StackLayerLimit = 8;

    private readonly object _fbLock = new();
    private readonly HashSet<OsSurface> _managedFramebuffers = new();
    private bool _closing;
    private int _activeAllocOps;

    private DisplayDevice(uint handle)
        : base(handle)
    {
    }

    public static OsResult TryOpen(string path, out DisplayDevice? device)
        => DeviceOpenHelper.TryOpenPath(
            path,
            OsErrorDomain.Display,
            &NativeDisplay.OpenPath,
            &NativeDisplay.Close,
            static h => new DisplayDevice(h),
            out device);

    public static DisplayDevice Open(string path)
        => DeviceOpenHelper.OpenPath(
            path,
            OsErrorDomain.Display,
            &NativeDisplay.OpenPath,
            &NativeDisplay.Close,
            static h => new DisplayDevice(h));

    public static OsResult TryOpenAlias(string alias, out DisplayDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(
            alias,
            optional,
            OsErrorDomain.Display,
            &NativeDisplay.Open,
            &NativeDisplay.Close,
            static h => new DisplayDevice(h),
            out device);

    public static DisplayDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(
            alias,
            OsErrorDomain.Display,
            &NativeDisplay.Open,
            &NativeDisplay.Close,
            static h => new DisplayDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out DisplayDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(
            descriptor,
            OsFamilyKind.Display,
            OsErrorDomain.Display,
            &NativeDisplay.OpenDevice,
            &NativeDisplay.Close,
            static h => new DisplayDevice(h),
            out device);

    public static DisplayDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(
            descriptor,
            OsFamilyKind.Display,
            OsErrorDomain.Display,
            &NativeDisplay.OpenDevice,
            &NativeDisplay.Close,
            static h => new DisplayDevice(h));

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.Display, &NativeDisplay.Abort);

    public void Abort()
        => AbortNative(&NativeDisplay.Abort, "DisplayDevice.Abort");

    public OsResult TryGetInfo(out DisplayInfo info)
        => TryQueryNative(OsErrorDomain.Display, &NativeDisplay.GetInfo, out info);

    public DisplayInfo GetInfo()
        => QueryNative<DisplayInfo>(&NativeDisplay.GetInfo, "DisplayDevice.GetInfo");

    public OsResult TryGetState(out DisplayState state)
        => TryQueryNative(OsErrorDomain.Display, &NativeDisplay.GetState, out state);

    public DisplayState GetState()
        => QueryNative<DisplayState>(&NativeDisplay.GetState, "DisplayDevice.GetState");

    public OsResult TrySetPower(DisplayPowerState state, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Display);
        }

        return NativeDisplay.SetPower(handle, (uint)state, deadline);
    }

    public OsResult TrySetPower(DisplayPowerState state)
        => TrySetPower(state, OsDeadline.Infinite);

    public void SetPower(DisplayPowerState state, OsDeadline deadline)
    {
        uint handle = GetHandleOrThrow();
        NativeDisplay.SetPower(handle, (uint)state, deadline).ThrowIfFailed("DisplayDevice.SetPower");
    }

    public void SetPower(DisplayPowerState state)
        => SetPower(state, OsDeadline.Infinite);

    public OsResult TrySetBrightness(uint brightnessPpm)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Display);
        }

        return NativeDisplay.SetBrightness(handle, brightnessPpm);
    }

    public void SetBrightness(uint brightnessPpm)
    {
        uint handle = GetHandleOrThrow();
        NativeDisplay.SetBrightness(handle, brightnessPpm).ThrowIfFailed("DisplayDevice.SetBrightness");
    }

    public OsResult TryAllocateFramebuffer(out OsSurface? framebuffer, OsSurfaceSpec? spec = null)
    {
        framebuffer = null;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Display);
        }

        return TryAllocateFramebufferWithHandle(handle, out framebuffer, spec);
    }

    public OsSurface AllocateFramebuffer(OsSurfaceSpec? spec = null)
    {
        uint handle = GetHandleOrThrow();
        TryAllocateFramebufferWithHandle(handle, out OsSurface? framebuffer, spec)
            .ThrowIfFailed("DisplayDevice.AllocateFramebuffer");
        return framebuffer!;
    }

    private OsResult TryAllocateFramebufferWithHandle(uint handle, out OsSurface? framebuffer, OsSurfaceSpec? spec)
    {
        framebuffer = null;
        lock (_fbLock)
        {
            if (_closing)
            {
                return OsResult.FromError(OsStatusCode.Busy, OsErrorDomain.Display);
            }

            _activeAllocOps++;
        }

        try
        {
            OsSurface? createdRef = null;
            OsResult res = OsSurface.TryCreateDisplayManaged(
                initNative: ptr =>
                {
                    if (spec.HasValue)
                    {
                        OsSurfaceSpec localSpec = spec.Value;
                        return NativeDisplay.FbAlloc(handle, &localSpec, ptr);
                    }

                    return NativeDisplay.FbAlloc(handle, null, ptr);
                },
                freeCallback: ptr => FreeManagedFramebuffer(ptr, createdRef),
                out OsSurface? created,
                ownerKeepAlive: this);

            if (res.IsFailed || created is null)
            {
                return res;
            }

            createdRef = created;
            bool rejectedByClose = false;
            lock (_fbLock)
            {
                if (_closing)
                {
                    rejectedByClose = true;
                }
                else
                {
                    _managedFramebuffers.Add(created);
                }
            }

            if (rejectedByClose)
            {
                OsResult disposeRes = created.TryDispose();
                if (disposeRes.IsFailed)
                {
                    lock (_fbLock)
                    {
                        _managedFramebuffers.Add(created);
                    }
                }

                return OsResult.FromError(OsStatusCode.Busy, OsErrorDomain.Display);
            }

            framebuffer = created;
            return OsResult.Ok;
        }
        finally
        {
            lock (_fbLock)
            {
                _activeAllocOps--;
                if (_activeAllocOps == 0)
                {
                    Monitor.PulseAll(_fbLock);
                }
            }
        }
    }

    public OsResult TryWrapFramebuffer(
        NativeBuffer buffer,
        OsSurfaceSpec spec,
        out OsSurface? framebuffer,
        uint strideBytes = 0)
    {
        framebuffer = null;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Display);
        }

        return OsSurface.TryWrapWritableSurface(
            OsErrorDomain.Display,
            handle,
            buffer,
            spec,
            strideBytes,
            &NativeDisplay.FbWrap,
            out framebuffer);
    }

    public OsSurface WrapFramebuffer(NativeBuffer buffer, OsSurfaceSpec spec, uint strideBytes = 0)
    {
        uint handle = GetHandleOrThrow();
        ArgumentNullException.ThrowIfNull(buffer);
        OsResult res = OsSurface.TryWrapWritableSurface(
            OsErrorDomain.Display,
            handle,
            buffer,
            spec,
            strideBytes,
            &NativeDisplay.FbWrap,
            out OsSurface? framebuffer,
            out bool bufferDisposed);
        if (bufferDisposed)
        {
            throw new ObjectDisposedException(nameof(NativeBuffer));
        }

        res.ThrowIfFailed("DisplayDevice.WrapFramebuffer");
        return framebuffer!;
    }

    public OsResult TryWrapFramebuffer(
        nint pinnedAddress,
        int length,
        OsSurfaceSpec spec,
        out OsSurface? framebuffer,
        uint strideBytes = 0)
    {
        framebuffer = null;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Display);
        }

        return TryWrapFramebufferWithHandle(handle, pinnedAddress, length, spec, strideBytes, out framebuffer);
    }

    public OsSurface WrapFramebuffer(nint pinnedAddress, int length, OsSurfaceSpec spec, uint strideBytes = 0)
    {
        uint handle = GetHandleOrThrow();
        TryWrapFramebufferWithHandle(handle, pinnedAddress, length, spec, strideBytes, out OsSurface? framebuffer)
            .ThrowIfFailed("DisplayDevice.WrapFramebuffer");
        return framebuffer!;
    }

    private static OsResult TryWrapFramebufferWithHandle(
        uint handle,
        nint pinnedAddress,
        int length,
        OsSurfaceSpec spec,
        uint strideBytes,
        out OsSurface? framebuffer)
        => OsSurface.TryWrapWritableSurface(
            OsErrorDomain.Display,
            handle,
            pinnedAddress,
            length,
            spec,
            strideBytes,
            keepAlive: null,
            &NativeDisplay.FbWrap,
            out framebuffer);

    public bool IsFramebufferInUse(OsSurface framebuffer)
    {
        uint handle = GetHandleOrThrow();
        ArgumentNullException.ThrowIfNull(framebuffer);
        if (!framebuffer.TryQueryDisplayInUse(handle, &NativeDisplay.FbInUse, out _, out bool inUse, out _))
        {
            return false;
        }

        GC.KeepAlive(framebuffer);
        return inUse;
    }

    public OsResult TryCommit(
        ReadOnlySpan<DisplayLayerConfig> layers,
        DisplayPresentMode mode,
        OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Display);
        }

        return TryCommitWithHandle(handle, layers, mode, deadline, out _);
    }

    private static OsResult TryCommitWithHandle(
        uint handle,
        ReadOnlySpan<DisplayLayerConfig> layers,
        DisplayPresentMode mode,
        OsDeadline deadline,
        out bool surfaceDisposed)
    {
        surfaceDisposed = false;
        if (layers.IsEmpty || layers.Length > MaxLayersAbi)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Display);
        }

        if (layers.Length <= StackLayerLimit)
        {
            NativeDisplayLayerCfg* stackLayers = stackalloc NativeDisplayLayerCfg[layers.Length];
            return TryCommitCore(handle, layers, stackLayers, mode, deadline, out surfaceDisposed);
        }

        NativeDisplayLayerCfg[] rentedLayers = ArrayPool<NativeDisplayLayerCfg>.Shared.Rent(layers.Length);
        try
        {
            fixed (NativeDisplayLayerCfg* nativeLayers = rentedLayers)
            {
                return TryCommitCore(handle, layers, nativeLayers, mode, deadline, out surfaceDisposed);
            }
        }
        finally
        {
            ArrayPool<NativeDisplayLayerCfg>.Shared.Return(rentedLayers);
        }
    }

    private static OsResult TryCommitCore(
        uint handle,
        ReadOnlySpan<DisplayLayerConfig> layers,
        NativeDisplayLayerCfg* nativeLayers,
        DisplayPresentMode mode,
        OsDeadline deadline,
        out bool surfaceDisposed)
    {
        surfaceDisposed = false;
        int pinnedLayerCount = 0;
        MemoryHandle[]? dirtyPins = null;
        int dirtyPinCount = 0;

        try
        {
            for (int i = 0; i < layers.Length; i++)
            {
                ref readonly DisplayLayerConfig layer = ref layers[i];
                nint surfacePtr = 0;
                if (layer.Surface is not null)
                {
                    if (!layer.Surface.TryPinNativePointer(out surfacePtr, out surfaceDisposed))
                    {
                        return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Display);
                    }

                    pinnedLayerCount = i + 1;
                }

                nint dirtyPtr = 0;
                uint dirtyCount = 0;
                if (!layer.DirtyRects.IsEmpty)
                {
                    dirtyPins ??= ArrayPool<MemoryHandle>.Shared.Rent(layers.Length);
                    MemoryHandle pin = layer.DirtyRects.Pin();
                    dirtyPins[dirtyPinCount++] = pin;
                    dirtyPtr = (nint)pin.Pointer;
                    dirtyCount = (uint)layer.DirtyRects.Length;
                }

                nativeLayers[i] = new NativeDisplayLayerCfg
                {
                    Surface = surfacePtr,
                    DirtyRects = dirtyPtr,
                    Dst = layer.Destination,
                    DirtyCount = dirtyCount,
                    ColorKeyRgb888 = layer.ColorKeyRgb888,
                    Blend = (uint)layer.BlendMode,
                    LayerIndex = layer.LayerIndex,
                    Opacity = layer.Opacity,
                    ColorKeyEnable = layer.ColorKeyEnable ? (byte)1 : (byte)0
                };
            }

            return NativeDisplay.Commit(handle, nativeLayers, (uint)layers.Length, (uint)mode, deadline);
        }
        finally
        {
            for (int i = 0; i < pinnedLayerCount; i++)
            {
                layers[i].Surface?.UnpinNativePointer();
            }

            if (dirtyPins is not null)
            {
                for (int i = 0; i < dirtyPinCount; i++)
                {
                    dirtyPins[i].Dispose();
                }

                ArrayPool<MemoryHandle>.Shared.Return(dirtyPins, clearArray: true);
            }
        }
    }

    public OsResult TryCommit(
        ReadOnlySpan<DisplayLayerConfig> layers,
        DisplayPresentMode mode = DisplayPresentMode.Sync)
        => TryCommit(layers, mode, OsDeadline.Infinite);

    public void Commit(
        ReadOnlySpan<DisplayLayerConfig> layers,
        DisplayPresentMode mode,
        OsDeadline deadline)
    {
        uint handle = GetHandleOrThrow();
        OsResult res = TryCommitWithHandle(handle, layers, mode, deadline, out bool surfaceDisposed);
        if (surfaceDisposed)
        {
            throw new ObjectDisposedException(nameof(OsSurface));
        }

        res.ThrowIfFailed("DisplayDevice.Commit");
    }

    public void Commit(
        ReadOnlySpan<DisplayLayerConfig> layers,
        DisplayPresentMode mode = DisplayPresentMode.Sync)
        => Commit(layers, mode, OsDeadline.Infinite);

    public OsResult TryPresent(
        OsSurface framebuffer,
        ReadOnlySpan<OsRect> dirtyRects,
        DisplayPresentMode mode,
        OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Display);
        }

        return TryPresentWithHandle(handle, framebuffer, dirtyRects, mode, deadline, out _);
    }

    private static OsResult TryPresentWithHandle(
        uint handle,
        OsSurface framebuffer,
        ReadOnlySpan<OsRect> dirtyRects,
        DisplayPresentMode mode,
        OsDeadline deadline,
        out bool surfaceDisposed)
    {
        surfaceDisposed = false;
        if (framebuffer is null || !framebuffer.TryPinNativePointer(out nint fbPtr, out surfaceDisposed))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Display);
        }

        try
        {
            if (dirtyRects.IsEmpty)
            {
                return NativeDisplay.Present(handle, fbPtr, null, 0u, (uint)mode, deadline);
            }

            fixed (OsRect* rectsPtr = dirtyRects)
            {
                return NativeDisplay.Present(handle, fbPtr, rectsPtr, (uint)dirtyRects.Length, (uint)mode, deadline);
            }
        }
        finally
        {
            framebuffer.UnpinNativePointer();
        }
    }

    public OsResult TryPresent(
        OsSurface framebuffer,
        ReadOnlySpan<OsRect> dirtyRects,
        DisplayPresentMode mode = DisplayPresentMode.Sync)
        => TryPresent(framebuffer, dirtyRects, mode, OsDeadline.Infinite);

    public OsResult TryPresent(
        OsSurface framebuffer,
        DisplayPresentMode mode,
        OsDeadline deadline)
        => TryPresent(framebuffer, ReadOnlySpan<OsRect>.Empty, mode, deadline);

    public OsResult TryPresent(
        OsSurface framebuffer,
        DisplayPresentMode mode = DisplayPresentMode.Sync)
        => TryPresent(framebuffer, ReadOnlySpan<OsRect>.Empty, mode, OsDeadline.Infinite);

    public void Present(
        OsSurface framebuffer,
        ReadOnlySpan<OsRect> dirtyRects,
        DisplayPresentMode mode,
        OsDeadline deadline)
    {
        uint handle = GetHandleOrThrow();
        ArgumentNullException.ThrowIfNull(framebuffer);
        OsResult res = TryPresentWithHandle(handle, framebuffer, dirtyRects, mode, deadline, out bool surfaceDisposed);
        if (surfaceDisposed)
        {
            throw new ObjectDisposedException(nameof(OsSurface));
        }

        res.ThrowIfFailed("DisplayDevice.Present");
    }

    public void Present(
        OsSurface framebuffer,
        ReadOnlySpan<OsRect> dirtyRects,
        DisplayPresentMode mode = DisplayPresentMode.Sync)
        => Present(framebuffer, dirtyRects, mode, OsDeadline.Infinite);

    public void Present(
        OsSurface framebuffer,
        DisplayPresentMode mode,
        OsDeadline deadline)
        => Present(framebuffer, ReadOnlySpan<OsRect>.Empty, mode, deadline);

    public void Present(
        OsSurface framebuffer,
        DisplayPresentMode mode = DisplayPresentMode.Sync)
        => Present(framebuffer, ReadOnlySpan<OsRect>.Empty, mode, OsDeadline.Infinite);

    public OsResult TryWaitVsync(OsDeadline deadline, out ulong vsyncSequence)
        => TryQueryWithDeadline(OsErrorDomain.Display, &NativeDisplay.WaitVsync, deadline, out vsyncSequence);

    public OsResult TryWaitVsync(out ulong vsyncSequence)
        => TryWaitVsync(OsDeadline.Infinite, out vsyncSequence);

    public ulong WaitVsync(OsDeadline deadline)
        => QueryWithDeadline<ulong>(&NativeDisplay.WaitVsync, deadline, "DisplayDevice.WaitVsync");

    public ulong WaitVsync()
        => WaitVsync(OsDeadline.Infinite);

    protected override OsResult OnBeforeClose(OsDeadline deadline)
    {
        bool readyToClose = false;
        try
        {
            OsSurface[] snapshot;
            lock (_fbLock)
            {
                _closing = true;
                while (_activeAllocOps > 0)
                {
                    Monitor.Wait(_fbLock);
                }

                if (_managedFramebuffers.Count == 0)
                {
                    readyToClose = true;
                    return OsResult.Ok;
                }

                snapshot = [.. _managedFramebuffers];
            }

            // Pre-flight side-effect-free check: inspect each managed FB under its own _gate.
            // If any active FB is CPU-mapped or pinned in-flight (e.g. Gfx2d/Jpeg), roll back
            // immediately without disposing other FBs or turning off display power.
            bool anyInUse = false;
            for (int i = 0; i < snapshot.Length; i++)
            {
                OsSurface fb = snapshot[i];
                if (!fb.TryQueryDisplayInUse(
                        NativeHandle,
                        &NativeDisplay.FbInUse,
                        out bool isMapped,
                        out bool inUse,
                        out bool isPinned))
                {
                    continue;
                }

                GC.KeepAlive(fb);
                if (isMapped || isPinned)
                {
                    return OsResult.FromError(OsStatusCode.Busy, OsErrorDomain.Display);
                }

                if (inUse)
                {
                    anyInUse = true;
                }
            }

            // If any managed FB is in active scanout, power off display FIRST before disposing
            // any framebuffer so a timeout/failure never leaves idle FBs half-destroyed.
            if (anyInUse)
            {
                OsResult powerRes = NativeDisplay.SetPower(NativeHandle, (uint)DisplayPowerState.Off, deadline);
                if (!powerRes.IsOk)
                {
                    return powerRes;
                }
            }

            // Hardware scanout is now stopped (or was already idle); dispose all snapshot FBs
            // and retain the first failure error code without masking it.
            OsResult firstDisposeError = OsResult.Ok;
            for (int i = 0; i < snapshot.Length; i++)
            {
                OsResult disposeRes = snapshot[i].TryDispose();
                if (disposeRes.IsFailed && firstDisposeError.IsOk)
                {
                    firstDisposeError = disposeRes;
                }
            }

            lock (_fbLock)
            {
                if (_managedFramebuffers.Count > 0)
                {
                    return firstDisposeError.IsFailed
                        ? firstDisposeError
                        : OsResult.FromError(OsStatusCode.Busy, OsErrorDomain.Display);
                }

                readyToClose = true;
                return OsResult.Ok;
            }
        }
        finally
        {
            if (!readyToClose)
            {
                lock (_fbLock)
                {
                    _closing = false;
                    Monitor.PulseAll(_fbLock);
                }
            }
        }
    }

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
    {
        bool closed = false;
        try
        {
            OsResult res = NativeDisplay.Close(handle, deadline);
            closed = res.IsOk;
            return res;
        }
        finally
        {
            if (!closed)
            {
                lock (_fbLock)
                {
                    _closing = false;
                    Monitor.PulseAll(_fbLock);
                }
            }
        }
    }

    private OsResult FreeManagedFramebuffer(nint surfacePtr, OsSurface? surface)
    {
        if (IsDisposed)
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Display);
        }

        OsResult res = NativeDisplay.FbFree(NativeHandle, surfacePtr);
        if (res.IsOk && surface is not null)
        {
            lock (_fbLock)
            {
                _managedFramebuffers.Remove(surface);
            }
        }

        return res;
    }
}
