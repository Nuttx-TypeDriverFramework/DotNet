using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

[Flags]
public enum AdcStreamFlags : uint
{
    None = 0u,
    Overrun = 1u << 0,
    HwError = 1u << 1,
    Aligned = 1u << 2
}

[Flags]
public enum AdcStreamEventMask : uint
{
    None = 0u,
    DataReady = 1u << 0,
    Overrun = 1u << 1,
    Error = 1u << 2,
    All = DataReady | Overrun | Error
}

/// <summary>
/// Blittable 16-byte stream read metadata mirroring C <c>os_adc_stream_rx_info</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct AdcStreamRxInfo : IEquatable<AdcStreamRxInfo>
{
    public readonly uint FramesRead;
    public readonly uint SamplesRead;
    public readonly uint DroppedFrames;
    public readonly AdcStreamFlags Flags;

    public bool Equals(AdcStreamRxInfo other)
        => FramesRead == other.FramesRead
           && SamplesRead == other.SamplesRead
           && DroppedFrames == other.DroppedFrames
           && Flags == other.Flags;

    public override bool Equals(object? obj) => obj is AdcStreamRxInfo other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(FramesRead, SamplesRead, DroppedFrames, Flags);

    public static bool operator ==(AdcStreamRxInfo left, AdcStreamRxInfo right) => left.Equals(right);

    public static bool operator !=(AdcStreamRxInfo left, AdcStreamRxInfo right) => !left.Equals(right);

    public override string ToString()
        => $"AdcStreamRxInfo(Frames={FramesRead}, Samples={SamplesRead}, Dropped={DroppedFrames}, Flags={Flags})";
}

/// <summary>
/// Blittable 24-byte static ADC stream snapshot mirroring C <c>os_adc_stream_info</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct AdcStreamInfo : IEquatable<AdcStreamInfo>
{
    public readonly byte ResolutionBits;
    public readonly byte ChannelCount;
    public readonly AdcInputMode InputMode;
    public readonly uint FullScaleCode;
    public readonly uint VrefMicrovolts;
    public readonly uint ActualSampleHz;
    public readonly uint RingFrames;

    public bool Equals(AdcStreamInfo other)
        => ResolutionBits == other.ResolutionBits
           && ChannelCount == other.ChannelCount
           && InputMode == other.InputMode
           && FullScaleCode == other.FullScaleCode
           && VrefMicrovolts == other.VrefMicrovolts
           && ActualSampleHz == other.ActualSampleHz
           && RingFrames == other.RingFrames;

    public override bool Equals(object? obj) => obj is AdcStreamInfo other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(
            ResolutionBits,
            ChannelCount,
            InputMode,
            FullScaleCode,
            VrefMicrovolts,
            ActualSampleHz,
            RingFrames);

    public static bool operator ==(AdcStreamInfo left, AdcStreamInfo right) => left.Equals(right);

    public static bool operator !=(AdcStreamInfo left, AdcStreamInfo right) => !left.Equals(right);

    public override string ToString()
        => $"AdcStreamInfo({ResolutionBits}b, Ch={ChannelCount}, Hz={ActualSampleHz}, Ring={RingFrames})";
}

/// <summary>
/// Exact 24-byte dynamic ADC stream telemetry snapshot mirroring C <c>os_adc_stream_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct AdcStreamState : IEquatable<AdcStreamState>
{
    public readonly ulong TotalFrames;
    public readonly uint OverrunCount;
    public readonly uint ErrorCount;
    public readonly uint QueuedFrames;
    private readonly byte _calibrated;

    public bool Calibrated => _calibrated != 0;

    public bool Equals(AdcStreamState other)
        => TotalFrames == other.TotalFrames
           && OverrunCount == other.OverrunCount
           && ErrorCount == other.ErrorCount
           && QueuedFrames == other.QueuedFrames
           && _calibrated == other._calibrated;

    public override bool Equals(object? obj) => obj is AdcStreamState other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(TotalFrames, OverrunCount, ErrorCount, QueuedFrames, _calibrated);

    public static bool operator ==(AdcStreamState left, AdcStreamState right) => left.Equals(right);

    public static bool operator !=(AdcStreamState left, AdcStreamState right) => !left.Equals(right);

    public override string ToString()
        => $"AdcStreamState(Total={TotalFrames}, Queued={QueuedFrames}, Overruns={OverrunCount}, Errors={ErrorCount})";
}

/// <summary>
/// Managed wrapper for a NuttX Typed continuous DMA ADC stream session (<c>os_adc_stream</c>).
/// Subscribe to data-ready/overrun/error events via
/// <see cref="OsWaitset.Bind(AdcStreamDevice, AdcStreamEventMask, ulong, WaitsetFlags)"/>.
/// </summary>
public sealed unsafe class AdcStreamDevice : TypedDeviceBase
{
    private AdcStreamDevice(uint handle)
        : base(handle)
    {
    }

    public static OsResult TryOpen(string path, out AdcStreamDevice? device)
        => DeviceOpenHelper.TryOpenPath(path, OsErrorDomain.Adc, &NativeAdcStream.OpenPath, &NativeAdcStream.Close, static h => new AdcStreamDevice(h), out device);

    public static AdcStreamDevice Open(string path)
        => DeviceOpenHelper.OpenPath(path, OsErrorDomain.Adc, &NativeAdcStream.OpenPath, &NativeAdcStream.Close, static h => new AdcStreamDevice(h));

    public static OsResult TryOpenAlias(string alias, out AdcStreamDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(alias, optional, OsErrorDomain.Adc, &NativeAdcStream.Open, &NativeAdcStream.Close, static h => new AdcStreamDevice(h), out device);

    public static AdcStreamDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(alias, OsErrorDomain.Adc, &NativeAdcStream.Open, &NativeAdcStream.Close, static h => new AdcStreamDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out AdcStreamDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(descriptor, OsFamilyKind.AdcStream, OsErrorDomain.Adc, &NativeAdcStream.OpenDevice, &NativeAdcStream.Close, static h => new AdcStreamDevice(h), out device);

    public static AdcStreamDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(descriptor, OsFamilyKind.AdcStream, OsErrorDomain.Adc, &NativeAdcStream.OpenDevice, &NativeAdcStream.Close, static h => new AdcStreamDevice(h));

    public OsResult TryRead(Span<ushort> samples, OsDeadline deadline, out AdcStreamRxInfo info)
    {
        info = default;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Adc);
        }

        AdcStreamRxInfo raw = default;
        fixed (ushort* ptr = samples)
        {
            OsResult res = NativeAdcStream.Read(handle, ptr, (uint)samples.Length, deadline, &raw);
            info = raw;
            return res;
        }
    }

    public OsResult TryRead(Span<ushort> samples, out AdcStreamRxInfo info)
        => TryRead(samples, OsDeadline.Infinite, out info);

    public AdcStreamRxInfo Read(Span<ushort> samples, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryRead(samples, deadline, out AdcStreamRxInfo info).ThrowIfFailed("AdcStreamDevice.Read");
        return info;
    }

    public AdcStreamRxInfo Read(Span<ushort> samples)
        => Read(samples, OsDeadline.Infinite);

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.Adc, &NativeAdcStream.Abort);

    public void Abort()
        => AbortNative(&NativeAdcStream.Abort, "AdcStreamDevice.Abort");

    public OsResult TryGetInfo(out AdcStreamInfo info)
        => TryQueryNative(OsErrorDomain.Adc, &NativeAdcStream.GetInfo, out info);

    public AdcStreamInfo GetInfo()
        => QueryNative<AdcStreamInfo>(&NativeAdcStream.GetInfo, "AdcStreamDevice.GetInfo");

    public OsResult TryGetState(out AdcStreamState state)
        => TryQueryNative(OsErrorDomain.Adc, &NativeAdcStream.GetState, out state);

    public AdcStreamState GetState()
        => QueryNative<AdcStreamState>(&NativeAdcStream.GetState, "AdcStreamDevice.GetState");

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeAdcStream.Close(handle, deadline);
}
