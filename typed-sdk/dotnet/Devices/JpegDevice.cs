using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

public enum JpegChroma : uint
{
    Default = 0,
    Chroma420 = 1,
    Chroma422 = 2,
    Chroma444 = 3,
    Gray = 4
}

[Flags]
public enum JpegCapabilities : uint
{
    None = 0,
    Decode = 1u << 0,
    Encode = 1u << 1,
    Chroma420 = 1u << 2,
    Chroma422 = 1u << 3,
    Chroma444 = 1u << 4,
    ChromaGray = 1u << 5,
    ProgressiveDecode = 1u << 6,
    MjpegAutoDht = 1u << 7,
    RestartMarkers = 1u << 8,
    DirectRgbDma = 1u << 9,
    SubrectClip = 1u << 10
}

public enum JpegErrorDetail : uint
{
    None = 0,
    BadHeader = 1,
    Truncated = 2,
    Progressive = 3,
    UnsupportedSof = 4,
    DimensionExceeded = 5,
    FormatUnsupported = 6,
    SurfaceReadOnly = 7,
    SurfaceMapped = 8,
    OutputTooSmall = 9,
    InvalidQuality = 10,
    DmaError = 11,
    HwError = 12,
    AbortTimeout = 13
}

/// <summary>
/// Parsed JPEG header metadata mirroring C <c>os_jpeg_image_info</c> (20 B).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct JpegImageInfo : IEquatable<JpegImageInfo>
{
    public readonly JpegChroma Chroma;
    public readonly ushort Width;
    public readonly ushort Height;
    public readonly ushort RestartInterval;
    public readonly byte Components;
    public readonly byte PrecisionBits;
    public readonly byte SofMarker;
    private readonly byte _progressive;
    private readonly byte _hasDht;
    private readonly byte _hasDqt;
    private readonly byte _hasJfif;
    private readonly byte _hasExif;
    private readonly byte _hwDecodable;

    public bool Progressive => _progressive != 0;

    public bool HasDht => _hasDht != 0;

    public bool HasDqt => _hasDqt != 0;

    public bool HasJfif => _hasJfif != 0;

    public bool HasExif => _hasExif != 0;

    public bool HwDecodable => _hwDecodable != 0;

    public bool Equals(JpegImageInfo other)
        => Chroma == other.Chroma
           && Width == other.Width
           && Height == other.Height
           && RestartInterval == other.RestartInterval
           && Components == other.Components
           && PrecisionBits == other.PrecisionBits
           && SofMarker == other.SofMarker
           && _progressive == other._progressive
           && _hasDht == other._hasDht
           && _hasDqt == other._hasDqt
           && _hasJfif == other._hasJfif
           && _hasExif == other._hasExif
           && _hwDecodable == other._hwDecodable;

    public override bool Equals(object? obj) => obj is JpegImageInfo other && Equals(other);

    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(Chroma);
        hash.Add(Width);
        hash.Add(Height);
        hash.Add(RestartInterval);
        hash.Add(Components);
        hash.Add(PrecisionBits);
        hash.Add(SofMarker);
        hash.Add(_progressive);
        hash.Add(_hasDht);
        hash.Add(_hasDqt);
        hash.Add(_hasJfif);
        hash.Add(_hasExif);
        hash.Add(_hwDecodable);
        return hash.ToHashCode();
    }

    public static bool operator ==(JpegImageInfo left, JpegImageInfo right) => left.Equals(right);

    public static bool operator !=(JpegImageInfo left, JpegImageInfo right) => !left.Equals(right);

    public override string ToString()
        => $"JpegImageInfo({Width}x{Height}, {Chroma}, HwDecodable={HwDecodable})";
}

/// <summary>
/// Blittable 6-byte decode options mirroring C <c>os_jpeg_decode_opts</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct JpegDecodeOptions : IEquatable<JpegDecodeOptions>
{
    public ushort DstX;
    public ushort DstY;
    private byte _clipToDst;

    public JpegDecodeOptions(ushort dstX, ushort dstY, bool clipToDst = false)
    {
        DstX = dstX;
        DstY = dstY;
        _clipToDst = clipToDst ? (byte)1 : (byte)0;
    }

    public bool ClipToDst
    {
        readonly get => _clipToDst != 0;
        set => _clipToDst = value ? (byte)1 : (byte)0;
    }

    public readonly bool Equals(JpegDecodeOptions other)
        => DstX == other.DstX && DstY == other.DstY && _clipToDst == other._clipToDst;

    public override readonly bool Equals(object? obj) => obj is JpegDecodeOptions other && Equals(other);

    public override readonly int GetHashCode() => HashCode.Combine(DstX, DstY, _clipToDst);

    public static bool operator ==(JpegDecodeOptions left, JpegDecodeOptions right) => left.Equals(right);

    public static bool operator !=(JpegDecodeOptions left, JpegDecodeOptions right) => !left.Equals(right);

    public override readonly string ToString()
        => $"JpegDecodeOptions(Dst=({DstX},{DstY}), ClipToDst={ClipToDst})";
}

/// <summary>
/// Blittable 16-byte encode options mirroring C <c>os_jpeg_encode_opts</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct JpegEncodeOptions : IEquatable<JpegEncodeOptions>
{
    public JpegChroma Chroma;
    public OsRect SourceRect;
    public byte Quality;

    public JpegEncodeOptions(byte quality = 0, JpegChroma chroma = JpegChroma.Default, OsRect sourceRect = default)
    {
        Chroma = chroma;
        SourceRect = sourceRect;
        Quality = quality;
    }

    public readonly bool Equals(JpegEncodeOptions other)
        => Chroma == other.Chroma && SourceRect.Equals(other.SourceRect) && Quality == other.Quality;

    public override readonly bool Equals(object? obj) => obj is JpegEncodeOptions other && Equals(other);

    public override readonly int GetHashCode() => HashCode.Combine(Chroma, SourceRect, Quality);

    public static bool operator ==(JpegEncodeOptions left, JpegEncodeOptions right) => left.Equals(right);

    public static bool operator !=(JpegEncodeOptions left, JpegEncodeOptions right) => !left.Equals(right);

    public override readonly string ToString()
        => $"JpegEncodeOptions(Quality={Quality}, Chroma={Chroma}, SrcRect={SourceRect})";
}

/// <summary>
/// Immutable hardware capability snapshot mirroring C <c>os_jpeg_info</c> (24 B).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct JpegInfo : IEquatable<JpegInfo>
{
    public readonly JpegCapabilities Capabilities;
    public readonly uint SupportedPixelFormatsMask;
    public readonly uint ClockHz;
    public readonly uint McuBufferBytes;
    public readonly ushort MaxWidth;
    public readonly ushort MaxHeight;
    public readonly ushort SurfaceAlignBytes;
    public readonly ushort SourceAlignBytes;

    public bool SupportsFormat(PixelFormat format)
        => format != PixelFormat.None
           && (uint)format < 32u
           && (SupportedPixelFormatsMask & (1u << (int)format)) != 0u;

    public bool Equals(JpegInfo other)
        => Capabilities == other.Capabilities
           && SupportedPixelFormatsMask == other.SupportedPixelFormatsMask
           && ClockHz == other.ClockHz
           && McuBufferBytes == other.McuBufferBytes
           && MaxWidth == other.MaxWidth
           && MaxHeight == other.MaxHeight
           && SurfaceAlignBytes == other.SurfaceAlignBytes
           && SourceAlignBytes == other.SourceAlignBytes;

    public override bool Equals(object? obj) => obj is JpegInfo other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(
            Capabilities,
            SupportedPixelFormatsMask,
            ClockHz,
            McuBufferBytes,
            MaxWidth,
            MaxHeight,
            SurfaceAlignBytes,
            SourceAlignBytes);

    public static bool operator ==(JpegInfo left, JpegInfo right) => left.Equals(right);

    public static bool operator !=(JpegInfo left, JpegInfo right) => !left.Equals(right);

    public override string ToString()
        => $"JpegInfo(Max={MaxWidth}x{MaxHeight}, Clock={ClockHz}Hz, Caps={Capabilities})";
}

/// <summary>
/// Dynamic runtime counters and status snapshot mirroring C <c>os_jpeg_state</c> (40 B).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct JpegState : IEquatable<JpegState>
{
    public readonly ulong DecodeCount;
    public readonly ulong EncodeCount;
    public readonly ulong PixelCount;
    public readonly uint ErrorCount;
    public readonly uint AbortCount;
    public readonly uint TimeoutCount;
    public readonly ushort OpenSessions;
    private readonly byte _busy;
    private readonly byte _faulted;

    public bool Busy => _busy != 0;

    public bool Faulted => _faulted != 0;

    public bool Equals(JpegState other)
        => DecodeCount == other.DecodeCount
           && EncodeCount == other.EncodeCount
           && PixelCount == other.PixelCount
           && ErrorCount == other.ErrorCount
           && AbortCount == other.AbortCount
           && TimeoutCount == other.TimeoutCount
           && OpenSessions == other.OpenSessions
           && _busy == other._busy
           && _faulted == other._faulted;

    public override bool Equals(object? obj) => obj is JpegState other && Equals(other);

    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(DecodeCount);
        hash.Add(EncodeCount);
        hash.Add(PixelCount);
        hash.Add(ErrorCount);
        hash.Add(AbortCount);
        hash.Add(TimeoutCount);
        hash.Add(OpenSessions);
        hash.Add(_busy);
        hash.Add(_faulted);
        return hash.ToHashCode();
    }

    public static bool operator ==(JpegState left, JpegState right) => left.Equals(right);

    public static bool operator !=(JpegState left, JpegState right) => !left.Equals(right);

    public override string ToString()
        => $"JpegState(Decoded={DecodeCount}, Encoded={EncodeCount}, Busy={Busy}, Faulted={Faulted})";
}

/// <summary>
/// Shared multi-session JPEG hardware codec wrapper for C <c>os_jpeg</c>.
/// </summary>
public sealed unsafe class JpegDevice : TypedDeviceBase
{
    private JpegDevice(uint handle)
        : base(handle)
    {
    }

    public static JpegErrorDetail GetErrorDetail(OsResult result)
        => result.Domain == OsErrorDomain.Jpeg
            ? (JpegErrorDetail)result.Detail
            : JpegErrorDetail.None;

    public static OsResult TryOpen(string path, out JpegDevice? device)
        => DeviceOpenHelper.TryOpenPath(
            path,
            OsErrorDomain.Jpeg,
            &NativeJpeg.OpenPath,
            &NativeJpeg.Close,
            static h => new JpegDevice(h),
            out device);

    public static JpegDevice Open(string path)
        => DeviceOpenHelper.OpenPath(
            path,
            OsErrorDomain.Jpeg,
            &NativeJpeg.OpenPath,
            &NativeJpeg.Close,
            static h => new JpegDevice(h));

    public static OsResult TryOpenAlias(string alias, out JpegDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(
            alias,
            optional,
            OsErrorDomain.Jpeg,
            &NativeJpeg.Open,
            &NativeJpeg.Close,
            static h => new JpegDevice(h),
            out device);

    public static JpegDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(
            alias,
            OsErrorDomain.Jpeg,
            &NativeJpeg.Open,
            &NativeJpeg.Close,
            static h => new JpegDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out JpegDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(
            descriptor,
            OsFamilyKind.Jpeg,
            OsErrorDomain.Jpeg,
            &NativeJpeg.OpenDevice,
            &NativeJpeg.Close,
            static h => new JpegDevice(h),
            out device);

    public static JpegDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(
            descriptor,
            OsFamilyKind.Jpeg,
            OsErrorDomain.Jpeg,
            &NativeJpeg.OpenDevice,
            &NativeJpeg.Close,
            static h => new JpegDevice(h));

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.Jpeg, &NativeJpeg.Abort);

    public void Abort()
        => AbortNative(&NativeJpeg.Abort, "JpegDevice.Abort");

    public OsResult TryGetInfo(out JpegInfo info)
        => TryQueryNative(OsErrorDomain.Jpeg, &NativeJpeg.GetInfo, out info);

    public JpegInfo GetInfo()
        => QueryNative<JpegInfo>(&NativeJpeg.GetInfo, "JpegDevice.GetInfo");

    public OsResult TryGetState(out JpegState state)
        => TryQueryNative(OsErrorDomain.Jpeg, &NativeJpeg.GetState, out state);

    public JpegState GetState()
        => QueryNative<JpegState>(&NativeJpeg.GetState, "JpegDevice.GetState");

    public OsResult TryAllocateSurface(
        OsSurfaceSpec spec,
        out OsSurface? surface,
        MemoryAllocPolicy policy = MemoryAllocPolicy.Large)
    {
        surface = null;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Jpeg);
        }

        return TryAllocateSurfaceWithHandle(handle, spec, policy, out surface);
    }

    public OsSurface AllocateSurface(
        OsSurfaceSpec spec,
        MemoryAllocPolicy policy = MemoryAllocPolicy.Large)
    {
        uint handle = GetHandleOrThrow();
        TryAllocateSurfaceWithHandle(handle, spec, policy, out OsSurface? surface)
            .ThrowIfFailed("JpegDevice.AllocateSurface");
        return surface!;
    }

    private static OsResult TryAllocateSurfaceWithHandle(
        uint handle,
        OsSurfaceSpec spec,
        MemoryAllocPolicy policy,
        out OsSurface? surface)
        => OsSurface.TryAllocateOwnedSurface(
            OsErrorDomain.Jpeg,
            handle,
            spec,
            policy,
            &NativeJpeg.SurfaceAlloc,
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
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Jpeg);
        }

        return OsSurface.TryWrapWritableSurface(
            OsErrorDomain.Jpeg,
            handle,
            buffer,
            spec,
            strideBytes,
            &NativeJpeg.SurfaceWrap,
            out surface);
    }

    public OsSurface WrapSurface(NativeBuffer buffer, OsSurfaceSpec spec, uint strideBytes = 0)
    {
        uint handle = GetHandleOrThrow();
        ArgumentNullException.ThrowIfNull(buffer);
        OsResult res = OsSurface.TryWrapWritableSurface(
            OsErrorDomain.Jpeg,
            handle,
            buffer,
            spec,
            strideBytes,
            &NativeJpeg.SurfaceWrap,
            out OsSurface? surface,
            out bool bufferDisposed);
        if (bufferDisposed)
        {
            throw new ObjectDisposedException(nameof(NativeBuffer));
        }

        res.ThrowIfFailed("JpegDevice.WrapSurface");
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
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Jpeg);
        }

        return TryWrapSurfaceWithHandle(handle, pinnedAddress, length, spec, strideBytes, out surface);
    }

    public OsSurface WrapSurface(nint pinnedAddress, int length, OsSurfaceSpec spec, uint strideBytes = 0)
    {
        uint handle = GetHandleOrThrow();
        TryWrapSurfaceWithHandle(handle, pinnedAddress, length, spec, strideBytes, out OsSurface? surface)
            .ThrowIfFailed("JpegDevice.WrapSurface");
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
            OsErrorDomain.Jpeg,
            handle,
            pinnedAddress,
            length,
            spec,
            strideBytes,
            keepAlive: null,
            &NativeJpeg.SurfaceWrap,
            out surface);

    public OsResult TryProbe(ReadOnlySpan<byte> jpegData, out JpegImageInfo imageInfo)
    {
        imageInfo = default;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Jpeg);
        }

        return TryProbeWithHandle(handle, jpegData, out imageInfo);
    }

    private static OsResult TryProbeWithHandle(uint handle, ReadOnlySpan<byte> jpegData, out JpegImageInfo imageInfo)
    {
        imageInfo = default;
        if (jpegData.IsEmpty)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Jpeg);
        }

        JpegImageInfo raw = default;
        fixed (byte* srcPtr = jpegData)
        {
            OsResult res = NativeJpeg.Probe(handle, srcPtr, (nuint)jpegData.Length, &raw);
            if (res.IsOk)
            {
                imageInfo = raw;
            }

            return res;
        }
    }

    public JpegImageInfo Probe(ReadOnlySpan<byte> jpegData)
    {
        uint handle = GetHandleOrThrow();
        TryProbeWithHandle(handle, jpegData, out JpegImageInfo info).ThrowIfFailed("JpegDevice.Probe");
        return info;
    }

    public OsResult TryDecode(
        ReadOnlySpan<byte> jpegData,
        OsSurface destination,
        OsDeadline deadline,
        JpegDecodeOptions? options = null)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Jpeg);
        }

        return TryDecodeWithHandle(handle, jpegData, destination, deadline, options, out _);
    }

    private static OsResult TryDecodeWithHandle(
        uint handle,
        ReadOnlySpan<byte> jpegData,
        OsSurface destination,
        OsDeadline deadline,
        JpegDecodeOptions? options,
        out bool surfaceDisposed)
    {
        surfaceDisposed = false;
        if (destination is null || !destination.TryPinNativePointer(out nint dstPtr, out surfaceDisposed))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Jpeg);
        }

        try
        {
            if (jpegData.IsEmpty)
            {
                return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Jpeg);
            }

            fixed (byte* srcPtr = jpegData)
            {
                if (options.HasValue)
                {
                    JpegDecodeOptions localOpts = options.Value;
                    return NativeJpeg.Decode(handle, srcPtr, (nuint)jpegData.Length, dstPtr, &localOpts, deadline);
                }

                return NativeJpeg.Decode(handle, srcPtr, (nuint)jpegData.Length, dstPtr, null, deadline);
            }
        }
        finally
        {
            destination.UnpinNativePointer();
        }
    }

    public OsResult TryDecode(
        ReadOnlySpan<byte> jpegData,
        OsSurface destination,
        JpegDecodeOptions? options = null)
        => TryDecode(jpegData, destination, OsDeadline.Infinite, options);

    public void Decode(
        ReadOnlySpan<byte> jpegData,
        OsSurface destination,
        OsDeadline deadline,
        JpegDecodeOptions? options = null)
    {
        uint handle = GetHandleOrThrow();
        ArgumentNullException.ThrowIfNull(destination);
        OsResult res = TryDecodeWithHandle(handle, jpegData, destination, deadline, options, out bool surfaceDisposed);
        if (surfaceDisposed)
        {
            throw new ObjectDisposedException(nameof(OsSurface));
        }

        res.ThrowIfFailed("JpegDevice.Decode");
    }

    public void Decode(
        ReadOnlySpan<byte> jpegData,
        OsSurface destination,
        JpegDecodeOptions? options = null)
        => Decode(jpegData, destination, OsDeadline.Infinite, options);

    public OsResult TryEncode(
        OsSurface source,
        Span<byte> destination,
        OsDeadline deadline,
        out int bytesWritten,
        JpegEncodeOptions? options = null)
    {
        bytesWritten = 0;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Jpeg);
        }

        return TryEncodeWithHandle(handle, source, destination, deadline, out bytesWritten, options, out _);
    }

    private static OsResult TryEncodeWithHandle(
        uint handle,
        OsSurface source,
        Span<byte> destination,
        OsDeadline deadline,
        out int bytesWritten,
        JpegEncodeOptions? options,
        out bool surfaceDisposed)
    {
        bytesWritten = 0;
        surfaceDisposed = false;
        if (source is null || !source.TryPinNativePointer(out nint srcPtr, out surfaceDisposed))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Jpeg);
        }

        try
        {
            if (destination.IsEmpty)
            {
                return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Jpeg);
            }

            nuint outLen = 0;
            fixed (byte* dstPtr = destination)
            {
                OsResult res;
                if (options.HasValue)
                {
                    JpegEncodeOptions localOpts = options.Value;
                    res = NativeJpeg.Encode(handle, srcPtr, dstPtr, (nuint)destination.Length, &outLen, &localOpts, deadline);
                }
                else
                {
                    res = NativeJpeg.Encode(handle, srcPtr, dstPtr, (nuint)destination.Length, &outLen, null, deadline);
                }

                if (res.IsOk)
                {
                    bytesWritten = checked((int)outLen);
                }

                return res;
            }
        }
        finally
        {
            source.UnpinNativePointer();
        }
    }

    public OsResult TryEncode(
        OsSurface source,
        Span<byte> destination,
        out int bytesWritten,
        JpegEncodeOptions? options = null)
        => TryEncode(source, destination, OsDeadline.Infinite, out bytesWritten, options);

    public int Encode(
        OsSurface source,
        Span<byte> destination,
        OsDeadline deadline,
        JpegEncodeOptions? options = null)
    {
        uint handle = GetHandleOrThrow();
        ArgumentNullException.ThrowIfNull(source);
        OsResult res = TryEncodeWithHandle(handle, source, destination, deadline, out int bytesWritten, options, out bool surfaceDisposed);
        if (surfaceDisposed)
        {
            throw new ObjectDisposedException(nameof(OsSurface));
        }

        res.ThrowIfFailed("JpegDevice.Encode");
        return bytesWritten;
    }

    public int Encode(
        OsSurface source,
        Span<byte> destination,
        JpegEncodeOptions? options = null)
        => Encode(source, destination, OsDeadline.Infinite, options);

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeJpeg.Close(handle, deadline);
}
