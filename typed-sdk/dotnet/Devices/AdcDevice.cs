using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

public enum AdcInputMode : uint
{
    SingleEnded = 0u,
    Differential = 1u
}

public enum AdcInternalKind : uint
{
    None = 0u,
    VrefInt = 1u,
    TempSensor = 2u,
    VbatDiv4 = 3u
}

/// <summary>
/// Blittable 20-byte static ADC channel snapshot mirroring C <c>os_adc_info</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct AdcInfo : IEquatable<AdcInfo>
{
    public readonly byte ResolutionBits;
    public readonly byte GroupChannelCount;
    public readonly AdcInputMode InputMode;
    public readonly AdcInternalKind InternalKind;
    public readonly uint FullScaleCode;
    public readonly uint VrefMicrovolts;

    public bool Equals(AdcInfo other)
        => ResolutionBits == other.ResolutionBits
           && GroupChannelCount == other.GroupChannelCount
           && InputMode == other.InputMode
           && InternalKind == other.InternalKind
           && FullScaleCode == other.FullScaleCode
           && VrefMicrovolts == other.VrefMicrovolts;

    public override bool Equals(object? obj) => obj is AdcInfo other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(
            ResolutionBits,
            GroupChannelCount,
            InputMode,
            InternalKind,
            FullScaleCode,
            VrefMicrovolts);

    public static bool operator ==(AdcInfo left, AdcInfo right) => left.Equals(right);

    public static bool operator !=(AdcInfo left, AdcInfo right) => !left.Equals(right);

    public override string ToString()
        => $"AdcInfo({ResolutionBits}b, Channels={GroupChannelCount}, Mode={InputMode}, Internal={InternalKind}, Vref={VrefMicrovolts}uV)";
}

/// <summary>
/// Blittable 12-byte dynamic ADC state snapshot mirroring C <c>os_adc_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct AdcState : IEquatable<AdcState>
{
    public readonly uint SampleCount;
    public readonly uint ErrorCount;
    private readonly byte _calibrated;

    public bool Calibrated => _calibrated != 0;

    public bool Equals(AdcState other)
        => SampleCount == other.SampleCount
           && ErrorCount == other.ErrorCount
           && _calibrated == other._calibrated;

    public override bool Equals(object? obj) => obj is AdcState other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(SampleCount, ErrorCount, _calibrated);

    public static bool operator ==(AdcState left, AdcState right) => left.Equals(right);

    public static bool operator !=(AdcState left, AdcState right) => !left.Equals(right);

    public override string ToString()
        => $"AdcState(Samples={SampleCount}, Errors={ErrorCount}, Calibrated={Calibrated})";
}

/// <summary>
/// Managed wrapper for a NuttX Typed on-demand ADC session (<c>os_adc</c>).
/// </summary>
public sealed unsafe class AdcDevice : TypedDeviceBase
{
    private AdcDevice(uint handle)
        : base(handle)
    {
    }

    public static OsResult TryOpen(string path, out AdcDevice? device)
        => DeviceOpenHelper.TryOpenPath(path, OsErrorDomain.Adc, &NativeAdc.OpenPath, &NativeAdc.Close, static h => new AdcDevice(h), out device);

    public static AdcDevice Open(string path)
        => DeviceOpenHelper.OpenPath(path, OsErrorDomain.Adc, &NativeAdc.OpenPath, &NativeAdc.Close, static h => new AdcDevice(h));

    public static OsResult TryOpenAlias(string alias, out AdcDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(alias, optional, OsErrorDomain.Adc, &NativeAdc.Open, &NativeAdc.Close, static h => new AdcDevice(h), out device);

    public static AdcDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(alias, OsErrorDomain.Adc, &NativeAdc.Open, &NativeAdc.Close, static h => new AdcDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out AdcDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(descriptor, OsFamilyKind.Adc, OsErrorDomain.Adc, &NativeAdc.OpenDevice, &NativeAdc.Close, static h => new AdcDevice(h), out device);

    public static AdcDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(descriptor, OsFamilyKind.Adc, OsErrorDomain.Adc, &NativeAdc.OpenDevice, &NativeAdc.Close, static h => new AdcDevice(h));

    public OsResult TryReadRaw(OsDeadline deadline, out int raw)
        => TryQueryWithDeadline(OsErrorDomain.Adc, &NativeAdc.ReadRaw, deadline, out raw);

    public OsResult TryReadRaw(out int raw)
        => TryReadRaw(OsDeadline.Infinite, out raw);

    public int ReadRaw(OsDeadline deadline)
        => QueryWithDeadline<int>(&NativeAdc.ReadRaw, deadline, "AdcDevice.ReadRaw");

    public int ReadRaw()
        => ReadRaw(OsDeadline.Infinite);

    public OsResult TryReadMicrovolts(OsDeadline deadline, out int microvolts)
        => TryQueryWithDeadline(OsErrorDomain.Adc, &NativeAdc.ReadUv, deadline, out microvolts);

    public OsResult TryReadMicrovolts(out int microvolts)
        => TryReadMicrovolts(OsDeadline.Infinite, out microvolts);

    public int ReadMicrovolts(OsDeadline deadline)
        => QueryWithDeadline<int>(&NativeAdc.ReadUv, deadline, "AdcDevice.ReadMicrovolts");

    public int ReadMicrovolts()
        => ReadMicrovolts(OsDeadline.Infinite);

    public OsResult TrySampleGroupRaw(Span<int> destination, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Adc);
        }

        fixed (int* ptr = destination)
        {
            return NativeAdc.SampleGroupRaw(handle, ptr, (uint)destination.Length, deadline);
        }
    }

    public OsResult TrySampleGroupRaw(Span<int> destination)
        => TrySampleGroupRaw(destination, OsDeadline.Infinite);

    public void SampleGroupRaw(Span<int> destination, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TrySampleGroupRaw(destination, deadline).ThrowIfFailed("AdcDevice.SampleGroupRaw");
    }

    public void SampleGroupRaw(Span<int> destination)
        => SampleGroupRaw(destination, OsDeadline.Infinite);

    public OsResult TryReadVrefMicrovolts(OsDeadline deadline, out uint vrefMicrovolts)
        => TryQueryWithDeadline(OsErrorDomain.Adc, &NativeAdc.ReadVrefUv, deadline, out vrefMicrovolts);

    public OsResult TryReadVrefMicrovolts(out uint vrefMicrovolts)
        => TryReadVrefMicrovolts(OsDeadline.Infinite, out vrefMicrovolts);

    public uint ReadVrefMicrovolts(OsDeadline deadline)
        => QueryWithDeadline<uint>(&NativeAdc.ReadVrefUv, deadline, "AdcDevice.ReadVrefMicrovolts");

    public uint ReadVrefMicrovolts()
        => ReadVrefMicrovolts(OsDeadline.Infinite);

    public OsResult TryReadTemperatureMillicelsius(uint vrefMicrovolts, OsDeadline deadline, out int millicelsius)
    {
        millicelsius = 0;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Adc);
        }

        int value = 0;
        OsResult res = NativeAdc.ReadTempMc(handle, vrefMicrovolts, &value, deadline);
        if (res.IsOk)
        {
            millicelsius = value;
        }

        return res;
    }

    public OsResult TryReadTemperatureMillicelsius(uint vrefMicrovolts, out int millicelsius)
        => TryReadTemperatureMillicelsius(vrefMicrovolts, OsDeadline.Infinite, out millicelsius);

    public int ReadTemperatureMillicelsius(uint vrefMicrovolts, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryReadTemperatureMillicelsius(vrefMicrovolts, deadline, out int millicelsius)
            .ThrowIfFailed("AdcDevice.ReadTemperatureMillicelsius");
        return millicelsius;
    }

    public int ReadTemperatureMillicelsius(uint vrefMicrovolts)
        => ReadTemperatureMillicelsius(vrefMicrovolts, OsDeadline.Infinite);

    public OsResult TryCalibrate(OsDeadline deadline)
        => TryInvokeWithDeadline(OsErrorDomain.Adc, &NativeAdc.Calibrate, deadline);

    public OsResult TryCalibrate()
        => TryCalibrate(OsDeadline.Infinite);

    public void Calibrate(OsDeadline deadline)
        => InvokeWithDeadline(&NativeAdc.Calibrate, deadline, "AdcDevice.Calibrate");

    public void Calibrate()
        => Calibrate(OsDeadline.Infinite);

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.Adc, &NativeAdc.Abort);

    public void Abort()
        => AbortNative(&NativeAdc.Abort, "AdcDevice.Abort");

    public OsResult TryGetInfo(out AdcInfo info)
        => TryQueryNative(OsErrorDomain.Adc, &NativeAdc.GetInfo, out info);

    public AdcInfo GetInfo()
        => QueryNative<AdcInfo>(&NativeAdc.GetInfo, "AdcDevice.GetInfo");

    public OsResult TryGetState(out AdcState state)
        => TryQueryNative(OsErrorDomain.Adc, &NativeAdc.GetState, out state);

    public AdcState GetState()
        => QueryNative<AdcState>(&NativeAdc.GetState, "AdcDevice.GetState");

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeAdc.Close(handle, deadline);
}
