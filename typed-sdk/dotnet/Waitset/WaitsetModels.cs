using System.Runtime.InteropServices;

namespace NuttX.Typed;

[Flags]
public enum WaitsetFlags : uint
{
    None = 0,
    OneShot = 1u << 0
}

/// <summary>
/// Event source discriminator mirroring <c>os_waitset_source_kind</c> and <c>os_family_kind</c>.
/// </summary>
public enum WaitsetSourceKind : uint
{
    None = 0,
    Uart = 1,
    Spi = 2,
    I2c = 3,
    Mtd = 4,
    Block = 5,
    UsbDev = 6,
    UsbSerial = 7,
    UsbBulk = 8,
    UsbMsc = 9,
    UsbNet = 10,
    Gpio = 11,
    Pwm = 12,
    Adc = 13,
    AdcStream = 14,
    Can = 15,
    Eth = 16,
    Display = 17,
    Gfx2d = 18,
    Jpeg = 19,
    Input = 20,
    Rtc = 21,
    Wdt = 22,
    Crc = 23,
    Rng = 24,
    Dac = 25,
    Timer = 26,
    Wake = 0x100u,
    Signal = 0x101u,
    CustomMin = 0x1000u
}

/// <summary>
/// Fixed 24-byte blittable event record mirroring C <c>os_waitset_event</c> across 32-bit and 64-bit ISAs.
/// </summary>
[StructLayout(LayoutKind.Sequential, Size = 24)]
public readonly struct WaitsetEvent : IEquatable<WaitsetEvent>
{
    public readonly ulong UserKey;
    public readonly uint Events;
    public readonly uint SourceKindRaw;
    internal readonly nint Entry;

    public WaitsetSourceKind SourceKind => (WaitsetSourceKind)SourceKindRaw;

    public OsFamilyKind Family => SourceKindRaw <= (uint)OsFamilyKind.Timer
        ? (OsFamilyKind)SourceKindRaw
        : OsFamilyKind.None;

    public bool IsWake => SourceKindRaw == (uint)WaitsetSourceKind.Wake;

    public bool IsSignal => SourceKindRaw == (uint)WaitsetSourceKind.Signal;

    public bool Equals(WaitsetEvent other)
        => UserKey == other.UserKey
           && Events == other.Events
           && SourceKindRaw == other.SourceKindRaw
           && Entry == other.Entry;

    public override bool Equals(object? obj) => obj is WaitsetEvent other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(UserKey, Events, SourceKindRaw, Entry);

    public static bool operator ==(WaitsetEvent left, WaitsetEvent right) => left.Equals(right);

    public static bool operator !=(WaitsetEvent left, WaitsetEvent right) => !left.Equals(right);

    public override string ToString()
        => $"WaitsetEvent(Source={SourceKind}, Key={UserKey}, Events=0x{Events:X8})";
}

/// <summary>
/// Exact 24-byte blittable telemetry snapshot mirroring C <c>os_waitset_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct WaitsetState : IEquatable<WaitsetState>
{
    public readonly uint BoundCount;
    public readonly uint ReadyCount;
    public readonly uint ActiveWaiters;
    public readonly uint SignalCount;
    public readonly uint WakeCount;
    private readonly byte _wakePending;
    private readonly byte _aborted;
    private readonly byte _reserved0;
    private readonly byte _reserved1;

    private WaitsetState(
        uint boundCount,
        uint readyCount,
        uint activeWaiters,
        uint signalCount,
        uint wakeCount,
        byte wakePending,
        byte aborted,
        byte reserved0,
        byte reserved1)
    {
        BoundCount = boundCount;
        ReadyCount = readyCount;
        ActiveWaiters = activeWaiters;
        SignalCount = signalCount;
        WakeCount = wakeCount;
        _wakePending = wakePending;
        _aborted = aborted;
        _reserved0 = reserved0;
        _reserved1 = reserved1;
    }

    public bool WakePending => _wakePending != 0;

    public bool Aborted => _aborted != 0;

    internal WaitsetState WithBoundCount(uint boundCount)
        => new(
            boundCount,
            ReadyCount,
            ActiveWaiters,
            SignalCount,
            WakeCount,
            _wakePending,
            _aborted,
            _reserved0,
            _reserved1);

    public bool Equals(WaitsetState other)
        => BoundCount == other.BoundCount
           && ReadyCount == other.ReadyCount
           && ActiveWaiters == other.ActiveWaiters
           && SignalCount == other.SignalCount
           && WakeCount == other.WakeCount
           && _wakePending == other._wakePending
           && _aborted == other._aborted;

    public override bool Equals(object? obj) => obj is WaitsetState other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(BoundCount, ReadyCount, ActiveWaiters, SignalCount, WakeCount, _wakePending, _aborted);

    public static bool operator ==(WaitsetState left, WaitsetState right) => left.Equals(right);

    public static bool operator !=(WaitsetState left, WaitsetState right) => !left.Equals(right);

    public override string ToString()
        => $"WaitsetState(Bound={BoundCount}, Ready={ReadyCount}, Waiters={ActiveWaiters}, Aborted={Aborted})";
}
