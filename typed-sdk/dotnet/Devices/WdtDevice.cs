using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

[Flags]
public enum WdtCapabilities : uint
{
    None = 0u,
    Window = 1u << 0,
    PretimeoutIrq = 1u << 1,
    Stoppable = 1u << 2,
    ReconfigureRunning = 1u << 3,
    DebugFreeze = 1u << 4,
    ResetCause = 1u << 5,
    All = Window | PretimeoutIrq | Stoppable | ReconfigureRunning | DebugFreeze | ResetCause
}

public enum WdtErrorDetail : uint
{
    None = 0u,
    TimeoutRange = 1u,
    WindowInvalid = 2u,
    PretimeoutUnsupported = 3u,
    AlreadyRunning = 4u,
    NotRunning = 5u,
    NonStoppable = 6u,
    HwSyncTimeout = 7u
}

[Flags]
public enum WdtEventMask : uint
{
    None = 0u,
    Pretimeout = 1u << 0,
    All = Pretimeout
}

/// <summary>
/// Exact 12-byte blittable watchdog configuration mirroring C <c>os_wdt_config</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct WdtConfig : IEquatable<WdtConfig>
{
    public readonly uint TimeoutUs;
    public readonly uint WindowMinUs;
    public readonly uint PretimeoutUs;

    public WdtConfig(uint timeoutUs, uint windowMinUs = 0u, uint pretimeoutUs = 0u)
    {
        TimeoutUs = timeoutUs;
        WindowMinUs = windowMinUs;
        PretimeoutUs = pretimeoutUs;
    }

    public bool Equals(WdtConfig other)
        => TimeoutUs == other.TimeoutUs
           && WindowMinUs == other.WindowMinUs
           && PretimeoutUs == other.PretimeoutUs;

    public override bool Equals(object? obj) => obj is WdtConfig other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(TimeoutUs, WindowMinUs, PretimeoutUs);

    public static bool operator ==(WdtConfig left, WdtConfig right) => left.Equals(right);

    public static bool operator !=(WdtConfig left, WdtConfig right) => !left.Equals(right);

    public override string ToString()
        => $"WdtConfig(TimeoutUs={TimeoutUs}, WindowMinUs={WindowMinUs}, PretimeoutUs={PretimeoutUs})";
}

/// <summary>
/// Exact 24-byte blittable static hardware watchdog snapshot mirroring C <c>os_wdt_info</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct WdtInfo : IEquatable<WdtInfo>
{
    public readonly uint MinTimeoutUs;
    public readonly uint MaxTimeoutUs;
    public readonly uint ClockHz;
    public readonly WdtCapabilities Capabilities;
    public readonly uint ClockTolerancePpm;
    private readonly byte _causedLastReset;
    private readonly byte _debugFreezeEnabled;
    private readonly byte _reserved0;
    private readonly byte _reserved1;

    public bool CausedLastReset => _causedLastReset != 0;

    public bool DebugFreezeEnabled => _debugFreezeEnabled != 0;

    public bool Equals(WdtInfo other)
        => MinTimeoutUs == other.MinTimeoutUs
           && MaxTimeoutUs == other.MaxTimeoutUs
           && ClockHz == other.ClockHz
           && Capabilities == other.Capabilities
           && ClockTolerancePpm == other.ClockTolerancePpm
           && _causedLastReset == other._causedLastReset
           && _debugFreezeEnabled == other._debugFreezeEnabled;

    public override bool Equals(object? obj) => obj is WdtInfo other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(
            MinTimeoutUs,
            MaxTimeoutUs,
            ClockHz,
            Capabilities,
            ClockTolerancePpm,
            _causedLastReset,
            _debugFreezeEnabled);

    public static bool operator ==(WdtInfo left, WdtInfo right) => left.Equals(right);

    public static bool operator !=(WdtInfo left, WdtInfo right) => !left.Equals(right);

    public override string ToString()
        => $"WdtInfo(TimeoutUs={MinTimeoutUs}..{MaxTimeoutUs}, ClockHz={ClockHz}, CausedReset={CausedLastReset}, Caps={Capabilities})";
}

/// <summary>
/// Exact 40-byte blittable runtime watchdog telemetry snapshot mirroring C <c>os_wdt_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct WdtState : IEquatable<WdtState>
{
    public readonly ulong LastFeedUs;
    public readonly ulong FeedCount;
    public readonly uint TimeoutUs;
    public readonly uint WindowMinUs;
    public readonly uint PretimeoutUs;
    public readonly uint PretimeoutCount;
    private readonly byte _running;
    private readonly byte _reserved0;
    private readonly byte _reserved1;
    private readonly byte _reserved2;
    private readonly byte _reserved3;
    private readonly byte _reserved4;
    private readonly byte _reserved5;
    private readonly byte _reserved6;

    public bool Running => _running != 0;

    public bool Equals(WdtState other)
        => LastFeedUs == other.LastFeedUs
           && FeedCount == other.FeedCount
           && TimeoutUs == other.TimeoutUs
           && WindowMinUs == other.WindowMinUs
           && PretimeoutUs == other.PretimeoutUs
           && PretimeoutCount == other.PretimeoutCount
           && _running == other._running;

    public override bool Equals(object? obj) => obj is WdtState other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(LastFeedUs, FeedCount, TimeoutUs, WindowMinUs, PretimeoutUs, PretimeoutCount, _running);

    public static bool operator ==(WdtState left, WdtState right) => left.Equals(right);

    public static bool operator !=(WdtState left, WdtState right) => !left.Equals(right);

    public override string ToString()
        => $"WdtState(Running={Running}, TimeoutUs={TimeoutUs}, Feeds={FeedCount}, Pretimeouts={PretimeoutCount})";
}

/// <summary>
/// Managed wrapper for a NuttX Typed Watchdog Timer peripheral (<c>os_wdt</c>).
/// For pre-timeout warning notifications, bind this device to an <see cref="OsWaitset"/>.
/// </summary>
public sealed unsafe class WdtDevice : TypedDeviceBase
{
    private WdtDevice(uint handle)
        : base(handle)
    {
    }

    public static WdtErrorDetail GetErrorDetail(OsResult result)
        => result.Domain == OsErrorDomain.Wdt ? (WdtErrorDetail)result.Detail : WdtErrorDetail.None;

    public static OsResult TryOpen(string path, out WdtDevice? device)
        => DeviceOpenHelper.TryOpenPath(
            path,
            OsErrorDomain.Wdt,
            &NativeWdt.OpenPath,
            &NativeWdt.Close,
            static h => new WdtDevice(h),
            out device);

    public static WdtDevice Open(string path)
        => DeviceOpenHelper.OpenPath(
            path,
            OsErrorDomain.Wdt,
            &NativeWdt.OpenPath,
            &NativeWdt.Close,
            static h => new WdtDevice(h));

    public static OsResult TryOpenAlias(string alias, out WdtDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(
            alias,
            optional,
            OsErrorDomain.Wdt,
            &NativeWdt.Open,
            &NativeWdt.Close,
            static h => new WdtDevice(h),
            out device);

    public static WdtDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(
            alias,
            OsErrorDomain.Wdt,
            &NativeWdt.Open,
            &NativeWdt.Close,
            static h => new WdtDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out WdtDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(
            descriptor,
            OsFamilyKind.Wdt,
            OsErrorDomain.Wdt,
            &NativeWdt.OpenDevice,
            &NativeWdt.Close,
            static h => new WdtDevice(h),
            out device);

    public static WdtDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(
            descriptor,
            OsFamilyKind.Wdt,
            OsErrorDomain.Wdt,
            &NativeWdt.OpenDevice,
            &NativeWdt.Close,
            static h => new WdtDevice(h));

    public OsResult TryGetInfo(out WdtInfo info)
        => TryQueryNative(OsErrorDomain.Wdt, &NativeWdt.GetInfo, out info);

    public WdtInfo GetInfo()
        => QueryNative<WdtInfo>(&NativeWdt.GetInfo, "WdtDevice.GetInfo");

    public OsResult TryGetState(out WdtState state)
        => TryQueryNative(OsErrorDomain.Wdt, &NativeWdt.GetState, out state);

    public WdtState GetState()
        => QueryNative<WdtState>(&NativeWdt.GetState, "WdtDevice.GetState");

    public OsResult TryStart(in WdtConfig config)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Wdt);
        }

        WdtConfig copy = config;
        return NativeWdt.Start(handle, &copy);
    }

    public void Start(in WdtConfig config)
    {
        _ = GetHandleOrThrow();
        TryStart(in config).ThrowIfFailed("WdtDevice.Start");
    }

    public void Start(uint timeoutUs, uint windowMinUs = 0u, uint pretimeoutUs = 0u)
    {
        var config = new WdtConfig(timeoutUs, windowMinUs, pretimeoutUs);
        Start(in config);
    }

    public OsResult TryFeed()
        => TryInvokeNative(OsErrorDomain.Wdt, &NativeWdt.Feed);

    public void Feed()
        => InvokeNative(&NativeWdt.Feed, "WdtDevice.Feed");

    public OsResult TryStop()
        => TryInvokeNative(OsErrorDomain.Wdt, &NativeWdt.Stop);

    public void Stop()
        => InvokeNative(&NativeWdt.Stop, "WdtDevice.Stop");

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeWdt.Close(handle, deadline);
}
