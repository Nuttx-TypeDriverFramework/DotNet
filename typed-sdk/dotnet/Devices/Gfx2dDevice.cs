using System.Buffers;
using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

[Flags]
public enum Gfx2dCapabilities : uint
{
    None = 0,
    Fill = 1u << 0,
    FillBlend = 1u << 1,
    Blit = 1u << 2,
    Pfc = 1u << 3,
    Blend = 1u << 4,
    BlendBackground = 1u << 5,
    MaskBlend = 1u << 6,
    AlphaMod = 1u << 7,
    ByteStride = 1u << 8
}

public enum Gfx2dOp : uint
{
    Fill = 1,
    FillBlend = 2,
    Blit = 3,
    Blend = 4,
    BlendBackground = 5,
    MaskBlend = 6
}

public enum Gfx2dAlphaMode : uint
{
    Passthrough = 0,
    Replace = 1,
    Multiply = 2
}

public enum Gfx2dErrorDetail : uint
{
    None = 0,
    InvalidOp = 1,
    InvalidGeometry = 2,
    FormatMismatch = 3,
    StrideOverflow = 4,
    OverlapHazard = 5,
    SurfaceReadOnly = 6,
    SurfaceMapped = 7,
    BusError = 8,
    ConfigError = 9,
    AbortTimeout = 10
}

/// <summary>
/// Immutable hardware capability snapshot mirroring C <c>os_gfx2d_info</c> (32 B).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct Gfx2dInfo : IEquatable<Gfx2dInfo>
{
    public readonly Gfx2dCapabilities Capabilities;
    public readonly uint SupportedSourceFormatsMask;
    public readonly uint SupportedDestinationFormatsMask;
    public readonly uint ClockHz;
    public readonly uint MaxLineOffsetBytes;
    public readonly ushort MaxWidth;
    public readonly ushort MaxHeight;
    public readonly ushort SurfaceAlignBytes;
    public readonly ushort SourceAlignBytes;
    public readonly byte BatchChunkSize;

    public bool SupportsSourceFormat(PixelFormat format)
        => format != PixelFormat.None
           && (uint)format < 32u
           && (SupportedSourceFormatsMask & (1u << (int)format)) != 0u;

    public bool SupportsDestinationFormat(PixelFormat format)
        => format != PixelFormat.None
           && (uint)format < 32u
           && (SupportedDestinationFormatsMask & (1u << (int)format)) != 0u;

    public bool Equals(Gfx2dInfo other)
        => Capabilities == other.Capabilities
           && SupportedSourceFormatsMask == other.SupportedSourceFormatsMask
           && SupportedDestinationFormatsMask == other.SupportedDestinationFormatsMask
           && ClockHz == other.ClockHz
           && MaxLineOffsetBytes == other.MaxLineOffsetBytes
           && MaxWidth == other.MaxWidth
           && MaxHeight == other.MaxHeight
           && SurfaceAlignBytes == other.SurfaceAlignBytes
           && SourceAlignBytes == other.SourceAlignBytes
           && BatchChunkSize == other.BatchChunkSize;

    public override bool Equals(object? obj) => obj is Gfx2dInfo other && Equals(other);

    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(Capabilities);
        hash.Add(SupportedSourceFormatsMask);
        hash.Add(SupportedDestinationFormatsMask);
        hash.Add(ClockHz);
        hash.Add(MaxLineOffsetBytes);
        hash.Add(MaxWidth);
        hash.Add(MaxHeight);
        hash.Add(SurfaceAlignBytes);
        hash.Add(SourceAlignBytes);
        hash.Add(BatchChunkSize);
        return hash.ToHashCode();
    }

    public static bool operator ==(Gfx2dInfo left, Gfx2dInfo right) => left.Equals(right);

    public static bool operator !=(Gfx2dInfo left, Gfx2dInfo right) => !left.Equals(right);

    public override string ToString()
        => $"Gfx2dInfo(Max={MaxWidth}x{MaxHeight}, Clock={ClockHz}Hz, Caps={Capabilities})";
}

/// <summary>
/// Dynamic runtime counters and status snapshot mirroring C <c>os_gfx2d_state</c> (40 B).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct Gfx2dState : IEquatable<Gfx2dState>
{
    public readonly ulong OpCount;
    public readonly ulong BatchCount;
    public readonly ulong PixelCount;
    public readonly uint ErrorCount;
    public readonly uint AbortCount;
    public readonly uint TimeoutCount;
    public readonly ushort OpenSessions;
    private readonly byte _busy;
    private readonly byte _faulted;

    public bool Busy => _busy != 0;

    public bool Faulted => _faulted != 0;

    public bool Equals(Gfx2dState other)
        => OpCount == other.OpCount
           && BatchCount == other.BatchCount
           && PixelCount == other.PixelCount
           && ErrorCount == other.ErrorCount
           && AbortCount == other.AbortCount
           && TimeoutCount == other.TimeoutCount
           && OpenSessions == other.OpenSessions
           && _busy == other._busy
           && _faulted == other._faulted;

    public override bool Equals(object? obj) => obj is Gfx2dState other && Equals(other);

    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(OpCount);
        hash.Add(BatchCount);
        hash.Add(PixelCount);
        hash.Add(ErrorCount);
        hash.Add(AbortCount);
        hash.Add(TimeoutCount);
        hash.Add(OpenSessions);
        hash.Add(_busy);
        hash.Add(_faulted);
        return hash.ToHashCode();
    }

    public static bool operator ==(Gfx2dState left, Gfx2dState right) => left.Equals(right);

    public static bool operator !=(Gfx2dState left, Gfx2dState right) => !left.Equals(right);

    public override string ToString()
        => $"Gfx2dState(Ops={OpCount}, Batches={BatchCount}, Busy={Busy}, Faulted={Faulted})";
}

/// <summary>
/// Type-safe managed descriptor for a 2D raster operation submitted via <see cref="Gfx2dDevice.SubmitBatch"/>.
/// </summary>
public readonly struct Gfx2dCommand
{
    public Gfx2dOp Op { get; }
    public OsSurface Destination { get; }
    public OsRect Rect { get; }
    public OsSurface? PrimarySource { get; }
    public OsSurface? Background { get; }
    public uint ColorArgb8888 { get; }
    public ushort SourceX { get; }
    public ushort SourceY { get; }
    public ushort BackgroundX { get; }
    public ushort BackgroundY { get; }
    public Gfx2dAlphaMode AlphaMode { get; }
    public byte Alpha { get; }

    private Gfx2dCommand(
        Gfx2dOp op,
        OsSurface destination,
        OsRect rect,
        OsSurface? primarySource = null,
        OsSurface? background = null,
        uint colorArgb8888 = 0,
        ushort sourceX = 0,
        ushort sourceY = 0,
        ushort backgroundX = 0,
        ushort backgroundY = 0,
        Gfx2dAlphaMode alphaMode = Gfx2dAlphaMode.Passthrough,
        byte alpha = 0xFF)
    {
        Op = op;
        Destination = destination;
        Rect = rect;
        PrimarySource = primarySource;
        Background = background;
        ColorArgb8888 = colorArgb8888;
        SourceX = sourceX;
        SourceY = sourceY;
        BackgroundX = backgroundX;
        BackgroundY = backgroundY;
        AlphaMode = alphaMode;
        Alpha = alpha;
    }

    public static Gfx2dCommand Fill(OsSurface destination, OsRect rect, uint colorArgb8888)
    {
        ArgumentNullException.ThrowIfNull(destination);
        return new Gfx2dCommand(Gfx2dOp.Fill, destination, rect, colorArgb8888: colorArgb8888);
    }

    public static Gfx2dCommand FillBlend(
        OsSurface destination,
        OsRect rect,
        uint colorArgb8888,
        OsSurface? background = null,
        ushort? backgroundX = null,
        ushort? backgroundY = null)
    {
        ArgumentNullException.ThrowIfNull(destination);
        return new Gfx2dCommand(
            Gfx2dOp.FillBlend,
            destination,
            rect,
            background: background ?? destination,
            colorArgb8888: colorArgb8888,
            backgroundX: backgroundX ?? rect.X,
            backgroundY: backgroundY ?? rect.Y);
    }

    public static Gfx2dCommand Blit(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface source,
        OsRect sourceRect,
        Gfx2dAlphaMode alphaMode = Gfx2dAlphaMode.Passthrough,
        byte alpha = 0xFF)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(source);
        return new Gfx2dCommand(
            Gfx2dOp.Blit,
            destination,
            new OsRect(dstX, dstY, sourceRect.Width, sourceRect.Height),
            primarySource: source,
            sourceX: sourceRect.X,
            sourceY: sourceRect.Y,
            alphaMode: alphaMode,
            alpha: alpha);
    }

    public static Gfx2dCommand Blend(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface foreground,
        OsRect foregroundRect,
        OsSurface? background = null,
        ushort? backgroundX = null,
        ushort? backgroundY = null,
        Gfx2dAlphaMode fgAlphaMode = Gfx2dAlphaMode.Passthrough,
        byte fgAlpha = 0xFF)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(foreground);
        return new Gfx2dCommand(
            Gfx2dOp.Blend,
            destination,
            new OsRect(dstX, dstY, foregroundRect.Width, foregroundRect.Height),
            primarySource: foreground,
            background: background ?? destination,
            sourceX: foregroundRect.X,
            sourceY: foregroundRect.Y,
            backgroundX: backgroundX ?? dstX,
            backgroundY: backgroundY ?? dstY,
            alphaMode: fgAlphaMode,
            alpha: fgAlpha);
    }

    public static Gfx2dCommand BlendBackground(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface foreground,
        OsRect foregroundRect,
        uint backgroundColorArgb8888,
        Gfx2dAlphaMode fgAlphaMode = Gfx2dAlphaMode.Passthrough,
        byte fgAlpha = 0xFF)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(foreground);
        return new Gfx2dCommand(
            Gfx2dOp.BlendBackground,
            destination,
            new OsRect(dstX, dstY, foregroundRect.Width, foregroundRect.Height),
            primarySource: foreground,
            colorArgb8888: backgroundColorArgb8888,
            sourceX: foregroundRect.X,
            sourceY: foregroundRect.Y,
            alphaMode: fgAlphaMode,
            alpha: fgAlpha);
    }

    public static Gfx2dCommand DrawMask(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface mask,
        OsRect maskRect,
        uint colorArgb8888,
        OsSurface? background = null,
        ushort? backgroundX = null,
        ushort? backgroundY = null)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(mask);
        return new Gfx2dCommand(
            Gfx2dOp.MaskBlend,
            destination,
            new OsRect(dstX, dstY, maskRect.Width, maskRect.Height),
            primarySource: mask,
            background: background ?? destination,
            colorArgb8888: colorArgb8888,
            sourceX: maskRect.X,
            sourceY: maskRect.Y,
            backgroundX: backgroundX ?? dstX,
            backgroundY: backgroundY ?? dstY);
    }

    internal bool TryPinToNative(out NativeGfx2dCmd native, out bool surfaceDisposed)
    {
        native = default;
        surfaceDisposed = false;
        if (Destination is null || !Destination.TryPinNativePointer(out nint dstPtr, out surfaceDisposed))
        {
            return false;
        }

        native.Op = (uint)Op;
        native.Dst = dstPtr;
        native.Rect = Rect;

        switch (Op)
        {
            case Gfx2dOp.Fill:
                native.Union.Fill = new NativeGfx2dCmdFill { ColorArgb8888 = ColorArgb8888 };
                return true;

            case Gfx2dOp.FillBlend:
                if (Background is null || !Background.TryPinNativePointer(out nint fillBgPtr, out surfaceDisposed))
                {
                    Destination.UnpinNativePointer();
                    native = default;
                    return false;
                }

                native.Union.FillBlend = new NativeGfx2dCmdFillBlend
                {
                    Bg = fillBgPtr,
                    ColorArgb8888 = ColorArgb8888,
                    BgX = BackgroundX,
                    BgY = BackgroundY
                };
                return true;

            case Gfx2dOp.Blit:
                if (PrimarySource is null || !PrimarySource.TryPinNativePointer(out nint blitSrcPtr, out surfaceDisposed))
                {
                    Destination.UnpinNativePointer();
                    native = default;
                    return false;
                }

                native.Union.Blit = new NativeGfx2dCmdBlit
                {
                    Src = blitSrcPtr,
                    SrcX = SourceX,
                    SrcY = SourceY,
                    AlphaMode = (uint)AlphaMode,
                    Alpha = Alpha
                };
                return true;

            case Gfx2dOp.Blend:
                if (PrimarySource is null || !PrimarySource.TryPinNativePointer(out nint blendFgPtr, out surfaceDisposed))
                {
                    Destination.UnpinNativePointer();
                    native = default;
                    return false;
                }

                if (Background is null || !Background.TryPinNativePointer(out nint blendBgPtr, out surfaceDisposed))
                {
                    PrimarySource.UnpinNativePointer();
                    Destination.UnpinNativePointer();
                    native = default;
                    return false;
                }

                native.Union.Blend = new NativeGfx2dCmdBlend
                {
                    Fg = blendFgPtr,
                    Bg = blendBgPtr,
                    FgX = SourceX,
                    FgY = SourceY,
                    BgX = BackgroundX,
                    BgY = BackgroundY,
                    FgAlphaMode = (uint)AlphaMode,
                    FgAlpha = Alpha
                };
                return true;

            case Gfx2dOp.BlendBackground:
                if (PrimarySource is null || !PrimarySource.TryPinNativePointer(out nint blendBgFgPtr, out surfaceDisposed))
                {
                    Destination.UnpinNativePointer();
                    native = default;
                    return false;
                }

                native.Union.BlendBg = new NativeGfx2dCmdBlendBg
                {
                    Fg = blendBgFgPtr,
                    BgColorArgb8888 = ColorArgb8888,
                    FgX = SourceX,
                    FgY = SourceY,
                    FgAlphaMode = (uint)AlphaMode,
                    FgAlpha = Alpha
                };
                return true;

            case Gfx2dOp.MaskBlend:
                if (PrimarySource is null || !PrimarySource.TryPinNativePointer(out nint maskPtr, out surfaceDisposed))
                {
                    Destination.UnpinNativePointer();
                    native = default;
                    return false;
                }

                if (Background is null || !Background.TryPinNativePointer(out nint maskBgPtr, out surfaceDisposed))
                {
                    PrimarySource.UnpinNativePointer();
                    Destination.UnpinNativePointer();
                    native = default;
                    return false;
                }

                native.Union.MaskBlend = new NativeGfx2dCmdMaskBlend
                {
                    Mask = maskPtr,
                    Bg = maskBgPtr,
                    ColorArgb8888 = ColorArgb8888,
                    MaskX = SourceX,
                    MaskY = SourceY,
                    BgX = BackgroundX,
                    BgY = BackgroundY
                };
                return true;

            default:
                Destination.UnpinNativePointer();
                native = default;
                return false;
        }
    }

    internal void UnpinSurfaces()
    {
        switch (Op)
        {
            case Gfx2dOp.Fill:
                Destination.UnpinNativePointer();
                break;

            case Gfx2dOp.FillBlend:
                Background?.UnpinNativePointer();
                Destination.UnpinNativePointer();
                break;

            case Gfx2dOp.Blit:
            case Gfx2dOp.BlendBackground:
                PrimarySource?.UnpinNativePointer();
                Destination.UnpinNativePointer();
                break;

            case Gfx2dOp.Blend:
            case Gfx2dOp.MaskBlend:
                Background?.UnpinNativePointer();
                PrimarySource?.UnpinNativePointer();
                Destination.UnpinNativePointer();
                break;
        }
    }

    public override string ToString()
        => $"Gfx2dCommand(Op={Op}, Rect={Rect}, AlphaMode={AlphaMode}, Alpha={Alpha})";
}

/// <summary>
/// Shared multi-session 2D hardware graphics accelerator wrapper for C <c>os_gfx2d</c>.
/// </summary>
public sealed unsafe class Gfx2dDevice : TypedDeviceBase
{
    private const int StackBatchLimit = 8;

    private Gfx2dDevice(uint handle)
        : base(handle)
    {
    }

    public static Gfx2dErrorDetail GetErrorDetail(OsResult result)
        => result.Domain == OsErrorDomain.Gfx2d
            ? (Gfx2dErrorDetail)result.Detail
            : Gfx2dErrorDetail.None;

    public static OsResult TryOpen(string path, out Gfx2dDevice? device)
        => DeviceOpenHelper.TryOpenPath(
            path,
            OsErrorDomain.Gfx2d,
            &NativeGfx2d.OpenPath,
            &NativeGfx2d.Close,
            static h => new Gfx2dDevice(h),
            out device);

    public static Gfx2dDevice Open(string path)
        => DeviceOpenHelper.OpenPath(
            path,
            OsErrorDomain.Gfx2d,
            &NativeGfx2d.OpenPath,
            &NativeGfx2d.Close,
            static h => new Gfx2dDevice(h));

    public static OsResult TryOpenAlias(string alias, out Gfx2dDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(
            alias,
            optional,
            OsErrorDomain.Gfx2d,
            &NativeGfx2d.Open,
            &NativeGfx2d.Close,
            static h => new Gfx2dDevice(h),
            out device);

    public static Gfx2dDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(
            alias,
            OsErrorDomain.Gfx2d,
            &NativeGfx2d.Open,
            &NativeGfx2d.Close,
            static h => new Gfx2dDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out Gfx2dDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(
            descriptor,
            OsFamilyKind.Gfx2d,
            OsErrorDomain.Gfx2d,
            &NativeGfx2d.OpenDevice,
            &NativeGfx2d.Close,
            static h => new Gfx2dDevice(h),
            out device);

    public static Gfx2dDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(
            descriptor,
            OsFamilyKind.Gfx2d,
            OsErrorDomain.Gfx2d,
            &NativeGfx2d.OpenDevice,
            &NativeGfx2d.Close,
            static h => new Gfx2dDevice(h));

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.Gfx2d, &NativeGfx2d.Abort);

    public void Abort()
        => AbortNative(&NativeGfx2d.Abort, "Gfx2dDevice.Abort");

    public OsResult TryGetInfo(out Gfx2dInfo info)
        => TryQueryNative(OsErrorDomain.Gfx2d, &NativeGfx2d.GetInfo, out info);

    public Gfx2dInfo GetInfo()
        => QueryNative<Gfx2dInfo>(&NativeGfx2d.GetInfo, "Gfx2dDevice.GetInfo");

    public OsResult TryGetState(out Gfx2dState state)
        => TryQueryNative(OsErrorDomain.Gfx2d, &NativeGfx2d.GetState, out state);

    public Gfx2dState GetState()
        => QueryNative<Gfx2dState>(&NativeGfx2d.GetState, "Gfx2dDevice.GetState");

    public OsResult TryAllocateSurface(
        OsSurfaceSpec spec,
        out OsSurface? surface,
        MemoryAllocPolicy policy = MemoryAllocPolicy.Large)
    {
        surface = null;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Gfx2d);
        }

        return TryAllocateSurfaceWithHandle(handle, spec, policy, out surface);
    }

    public OsSurface AllocateSurface(
        OsSurfaceSpec spec,
        MemoryAllocPolicy policy = MemoryAllocPolicy.Large)
    {
        uint handle = GetHandleOrThrow();
        TryAllocateSurfaceWithHandle(handle, spec, policy, out OsSurface? surface)
            .ThrowIfFailed("Gfx2dDevice.AllocateSurface");
        return surface!;
    }

    private static OsResult TryAllocateSurfaceWithHandle(
        uint handle,
        OsSurfaceSpec spec,
        MemoryAllocPolicy policy,
        out OsSurface? surface)
        => OsSurface.TryAllocateOwnedSurface(
            OsErrorDomain.Gfx2d,
            handle,
            spec,
            policy,
            &NativeGfx2d.SurfaceAlloc,
            out surface);

    public OsResult TryWrapSurface(
        NativeBuffer buffer,
        OsSurfaceSpec spec,
        out OsSurface? surface,
        uint strideBytes = 0)
    {
        surface = null;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Gfx2d);
        }

        return OsSurface.TryWrapWritableSurface(
            OsErrorDomain.Gfx2d,
            handle,
            buffer,
            spec,
            strideBytes,
            &NativeGfx2d.SurfaceWrap,
            out surface);
    }

    public OsSurface WrapSurface(NativeBuffer buffer, OsSurfaceSpec spec, uint strideBytes = 0)
    {
        uint handle = GetHandleOrThrow();
        ArgumentNullException.ThrowIfNull(buffer);
        OsResult res = OsSurface.TryWrapWritableSurface(
            OsErrorDomain.Gfx2d,
            handle,
            buffer,
            spec,
            strideBytes,
            &NativeGfx2d.SurfaceWrap,
            out OsSurface? surface,
            out bool bufferDisposed);
        if (bufferDisposed)
        {
            throw new ObjectDisposedException(nameof(NativeBuffer));
        }

        res.ThrowIfFailed("Gfx2dDevice.WrapSurface");
        return surface!;
    }

    public OsResult TryWrapSurface(
        nint pinnedAddress,
        int length,
        OsSurfaceSpec spec,
        out OsSurface? surface,
        uint strideBytes = 0)
    {
        surface = null;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Gfx2d);
        }

        return TryWrapSurfaceWithHandle(handle, pinnedAddress, length, spec, strideBytes, out surface);
    }

    public OsSurface WrapSurface(nint pinnedAddress, int length, OsSurfaceSpec spec, uint strideBytes = 0)
    {
        uint handle = GetHandleOrThrow();
        TryWrapSurfaceWithHandle(handle, pinnedAddress, length, spec, strideBytes, out OsSurface? surface)
            .ThrowIfFailed("Gfx2dDevice.WrapSurface");
        return surface!;
    }

    private static OsResult TryWrapSurfaceWithHandle(
        uint handle,
        nint pinnedAddress,
        int length,
        OsSurfaceSpec spec,
        uint strideBytes,
        out OsSurface? surface)
        => OsSurface.TryWrapWritableSurface(
            OsErrorDomain.Gfx2d,
            handle,
            pinnedAddress,
            length,
            spec,
            strideBytes,
            keepAlive: null,
            &NativeGfx2d.SurfaceWrap,
            out surface);

    public OsResult TrySubmitBatch(
        ReadOnlySpan<Gfx2dCommand> commands,
        OsDeadline deadline,
        out int completedCount)
    {
        completedCount = 0;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Gfx2d);
        }

        return TrySubmitBatchWithHandle(handle, commands, deadline, out completedCount, out _);
    }

    private static OsResult TrySubmitBatchWithHandle(
        uint handle,
        ReadOnlySpan<Gfx2dCommand> commands,
        OsDeadline deadline,
        out int completedCount,
        out bool surfaceDisposed)
    {
        completedCount = 0;
        surfaceDisposed = false;
        if (commands.IsEmpty)
        {
            uint zero = 0;
            OsResult emptyRes = NativeGfx2d.SubmitBatch(handle, null, 0u, &zero, deadline);
            completedCount = checked((int)zero);
            return emptyRes;
        }

        if (commands.Length <= StackBatchLimit)
        {
            NativeGfx2dCmd* stackCmds = stackalloc NativeGfx2dCmd[commands.Length];
            return TrySubmitBatchCore(handle, commands, stackCmds, deadline, out completedCount, out surfaceDisposed);
        }

        NativeGfx2dCmd[] rented = ArrayPool<NativeGfx2dCmd>.Shared.Rent(commands.Length);
        try
        {
            fixed (NativeGfx2dCmd* ptr = rented)
            {
                return TrySubmitBatchCore(handle, commands, ptr, deadline, out completedCount, out surfaceDisposed);
            }
        }
        finally
        {
            ArrayPool<NativeGfx2dCmd>.Shared.Return(rented);
        }
    }

    public OsResult TrySubmitBatch(ReadOnlySpan<Gfx2dCommand> commands, out int completedCount)
        => TrySubmitBatch(commands, OsDeadline.Infinite, out completedCount);

    public int SubmitBatch(ReadOnlySpan<Gfx2dCommand> commands, OsDeadline deadline)
    {
        uint handle = GetHandleOrThrow();
        OsResult res = TrySubmitBatchWithHandle(handle, commands, deadline, out int completedCount, out bool surfaceDisposed);
        if (surfaceDisposed)
        {
            throw new ObjectDisposedException(nameof(OsSurface));
        }

        res.ThrowIfFailed("Gfx2dDevice.SubmitBatch");
        return completedCount;
    }

    public int SubmitBatch(ReadOnlySpan<Gfx2dCommand> commands)
        => SubmitBatch(commands, OsDeadline.Infinite);

    public OsResult TryFill(OsSurface destination, OsRect rect, uint colorArgb8888, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Gfx2d);
        }

        if (destination is null)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Gfx2d);
        }

        return TrySubmitSingleWithHandle(handle, Gfx2dCommand.Fill(destination, rect, colorArgb8888), deadline, out _);
    }

    public OsResult TryFill(OsSurface destination, OsRect rect, uint colorArgb8888)
        => TryFill(destination, rect, colorArgb8888, OsDeadline.Infinite);

    public void Fill(OsSurface destination, OsRect rect, uint colorArgb8888, OsDeadline deadline)
    {
        uint handle = GetHandleOrThrow();
        ArgumentNullException.ThrowIfNull(destination);
        SubmitSingleWithHandleOrThrow(handle, Gfx2dCommand.Fill(destination, rect, colorArgb8888), deadline, "Gfx2dDevice.Fill");
    }

    public void Fill(OsSurface destination, OsRect rect, uint colorArgb8888)
        => Fill(destination, rect, colorArgb8888, OsDeadline.Infinite);

    public OsResult TryFillBlend(OsSurface destination, OsRect rect, uint colorArgb8888, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Gfx2d);
        }

        if (destination is null)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Gfx2d);
        }

        return TrySubmitSingleWithHandle(handle, Gfx2dCommand.FillBlend(destination, rect, colorArgb8888), deadline, out _);
    }

    public OsResult TryFillBlend(OsSurface destination, OsRect rect, uint colorArgb8888)
        => TryFillBlend(destination, rect, colorArgb8888, OsDeadline.Infinite);

    public void FillBlend(OsSurface destination, OsRect rect, uint colorArgb8888, OsDeadline deadline)
    {
        uint handle = GetHandleOrThrow();
        ArgumentNullException.ThrowIfNull(destination);
        SubmitSingleWithHandleOrThrow(
            handle,
            Gfx2dCommand.FillBlend(destination, rect, colorArgb8888),
            deadline,
            "Gfx2dDevice.FillBlend");
    }

    public void FillBlend(OsSurface destination, OsRect rect, uint colorArgb8888)
        => FillBlend(destination, rect, colorArgb8888, OsDeadline.Infinite);

    public OsResult TryBlit(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface source,
        OsRect sourceRect,
        OsDeadline deadline,
        Gfx2dAlphaMode alphaMode = Gfx2dAlphaMode.Passthrough,
        byte alpha = 0xFF)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Gfx2d);
        }

        if (destination is null || source is null)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Gfx2d);
        }

        return TrySubmitSingleWithHandle(
            handle,
            Gfx2dCommand.Blit(destination, dstX, dstY, source, sourceRect, alphaMode, alpha),
            deadline,
            out _);
    }

    public OsResult TryBlit(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface source,
        OsRect sourceRect,
        Gfx2dAlphaMode alphaMode = Gfx2dAlphaMode.Passthrough,
        byte alpha = 0xFF)
        => TryBlit(destination, dstX, dstY, source, sourceRect, OsDeadline.Infinite, alphaMode, alpha);

    public void Blit(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface source,
        OsRect sourceRect,
        OsDeadline deadline,
        Gfx2dAlphaMode alphaMode = Gfx2dAlphaMode.Passthrough,
        byte alpha = 0xFF)
    {
        uint handle = GetHandleOrThrow();
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(source);
        SubmitSingleWithHandleOrThrow(
            handle,
            Gfx2dCommand.Blit(destination, dstX, dstY, source, sourceRect, alphaMode, alpha),
            deadline,
            "Gfx2dDevice.Blit");
    }

    public void Blit(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface source,
        OsRect sourceRect,
        Gfx2dAlphaMode alphaMode = Gfx2dAlphaMode.Passthrough,
        byte alpha = 0xFF)
        => Blit(destination, dstX, dstY, source, sourceRect, OsDeadline.Infinite, alphaMode, alpha);

    public OsResult TryBlend(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface foreground,
        OsRect foregroundRect,
        byte opacity,
        OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Gfx2d);
        }

        if (destination is null || foreground is null)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Gfx2d);
        }

        Gfx2dAlphaMode fgAlphaMode = opacity == 0xFF ? Gfx2dAlphaMode.Passthrough : Gfx2dAlphaMode.Multiply;
        return TrySubmitSingleWithHandle(
            handle,
            Gfx2dCommand.Blend(destination, dstX, dstY, foreground, foregroundRect, fgAlphaMode: fgAlphaMode, fgAlpha: opacity),
            deadline,
            out _);
    }

    public OsResult TryBlend(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface foreground,
        OsRect foregroundRect,
        byte opacity = 0xFF)
        => TryBlend(destination, dstX, dstY, foreground, foregroundRect, opacity, OsDeadline.Infinite);

    public void Blend(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface foreground,
        OsRect foregroundRect,
        byte opacity,
        OsDeadline deadline)
    {
        uint handle = GetHandleOrThrow();
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(foreground);
        Gfx2dAlphaMode fgAlphaMode = opacity == 0xFF ? Gfx2dAlphaMode.Passthrough : Gfx2dAlphaMode.Multiply;
        SubmitSingleWithHandleOrThrow(
            handle,
            Gfx2dCommand.Blend(destination, dstX, dstY, foreground, foregroundRect, fgAlphaMode: fgAlphaMode, fgAlpha: opacity),
            deadline,
            "Gfx2dDevice.Blend");
    }

    public void Blend(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface foreground,
        OsRect foregroundRect,
        byte opacity = 0xFF)
        => Blend(destination, dstX, dstY, foreground, foregroundRect, opacity, OsDeadline.Infinite);

    public OsResult TryBlendBackground(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface foreground,
        OsRect foregroundRect,
        uint backgroundColorArgb8888,
        byte opacity,
        OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Gfx2d);
        }

        if (destination is null || foreground is null)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Gfx2d);
        }

        Gfx2dAlphaMode fgAlphaMode = opacity == 0xFF ? Gfx2dAlphaMode.Passthrough : Gfx2dAlphaMode.Multiply;
        return TrySubmitSingleWithHandle(
            handle,
            Gfx2dCommand.BlendBackground(
                destination,
                dstX,
                dstY,
                foreground,
                foregroundRect,
                backgroundColorArgb8888,
                fgAlphaMode,
                opacity),
            deadline,
            out _);
    }

    public OsResult TryBlendBackground(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface foreground,
        OsRect foregroundRect,
        uint backgroundColorArgb8888,
        byte opacity = 0xFF)
        => TryBlendBackground(destination, dstX, dstY, foreground, foregroundRect, backgroundColorArgb8888, opacity, OsDeadline.Infinite);

    public void BlendBackground(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface foreground,
        OsRect foregroundRect,
        uint backgroundColorArgb8888,
        byte opacity,
        OsDeadline deadline)
    {
        uint handle = GetHandleOrThrow();
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(foreground);
        Gfx2dAlphaMode fgAlphaMode = opacity == 0xFF ? Gfx2dAlphaMode.Passthrough : Gfx2dAlphaMode.Multiply;
        SubmitSingleWithHandleOrThrow(
            handle,
            Gfx2dCommand.BlendBackground(
                destination,
                dstX,
                dstY,
                foreground,
                foregroundRect,
                backgroundColorArgb8888,
                fgAlphaMode,
                opacity),
            deadline,
            "Gfx2dDevice.BlendBackground");
    }

    public void BlendBackground(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface foreground,
        OsRect foregroundRect,
        uint backgroundColorArgb8888,
        byte opacity = 0xFF)
        => BlendBackground(destination, dstX, dstY, foreground, foregroundRect, backgroundColorArgb8888, opacity, OsDeadline.Infinite);

    public OsResult TryDrawMask(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface mask,
        OsRect maskRect,
        uint colorArgb8888,
        OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Gfx2d);
        }

        if (destination is null || mask is null)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Gfx2d);
        }

        return TrySubmitSingleWithHandle(
            handle,
            Gfx2dCommand.DrawMask(destination, dstX, dstY, mask, maskRect, colorArgb8888),
            deadline,
            out _);
    }

    public OsResult TryDrawMask(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface mask,
        OsRect maskRect,
        uint colorArgb8888)
        => TryDrawMask(destination, dstX, dstY, mask, maskRect, colorArgb8888, OsDeadline.Infinite);

    public void DrawMask(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface mask,
        OsRect maskRect,
        uint colorArgb8888,
        OsDeadline deadline)
    {
        uint handle = GetHandleOrThrow();
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(mask);
        SubmitSingleWithHandleOrThrow(
            handle,
            Gfx2dCommand.DrawMask(destination, dstX, dstY, mask, maskRect, colorArgb8888),
            deadline,
            "Gfx2dDevice.DrawMask");
    }

    public void DrawMask(
        OsSurface destination,
        ushort dstX,
        ushort dstY,
        OsSurface mask,
        OsRect maskRect,
        uint colorArgb8888)
        => DrawMask(destination, dstX, dstY, mask, maskRect, colorArgb8888, OsDeadline.Infinite);

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeGfx2d.Close(handle, deadline);

    private static void SubmitSingleWithHandleOrThrow(
        uint handle,
        in Gfx2dCommand command,
        OsDeadline deadline,
        string operation)
    {
        OsResult res = TrySubmitSingleWithHandle(handle, in command, deadline, out bool surfaceDisposed);
        if (surfaceDisposed)
        {
            throw new ObjectDisposedException(nameof(OsSurface));
        }

        res.ThrowIfFailed(operation);
    }

    private static OsResult TrySubmitSingleWithHandle(
        uint handle,
        in Gfx2dCommand command,
        OsDeadline deadline,
        out bool surfaceDisposed)
    {
        if (!command.TryPinToNative(out NativeGfx2dCmd nativeCmd, out surfaceDisposed))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Gfx2d);
        }

        try
        {
            return NativeGfx2d.SubmitBatch(handle, &nativeCmd, 1u, null, deadline);
        }
        finally
        {
            command.UnpinSurfaces();
        }
    }

    private static OsResult TrySubmitBatchCore(
        uint handle,
        ReadOnlySpan<Gfx2dCommand> commands,
        NativeGfx2dCmd* nativeCmds,
        OsDeadline deadline,
        out int completedCount,
        out bool surfaceDisposed)
    {
        completedCount = 0;
        surfaceDisposed = false;
        int pinnedCount = 0;
        try
        {
            for (int i = 0; i < commands.Length; i++)
            {
                if (!commands[i].TryPinToNative(out nativeCmds[i], out surfaceDisposed))
                {
                    return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Gfx2d);
                }

                pinnedCount = i + 1;
            }

            uint nativeCompleted = 0;
            OsResult res = NativeGfx2d.SubmitBatch(handle, nativeCmds, (uint)commands.Length, &nativeCompleted, deadline);
            completedCount = checked((int)nativeCompleted);
            return res;
        }
        finally
        {
            for (int i = 0; i < pinnedCount; i++)
            {
                commands[i].UnpinSurfaces();
            }
        }
    }
}
