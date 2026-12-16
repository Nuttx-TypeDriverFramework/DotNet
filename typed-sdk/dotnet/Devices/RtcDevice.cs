using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

[Flags]
public enum RtcCapabilities : uint
{
    None = 0u,
    Subsecond = 1u << 0,
    Alarm = 1u << 1,
    BackupReg = 1u << 3,
    Calibration = 1u << 4,
    ExternalI2c = 1u << 5
}

public enum RtcClockSource : uint
{
    Unknown = 0u,
    Lse = 1u,
    Lsi = 2u,
    HseDiv = 3u,
    External = 4u
}

public enum RtcErrorDetail : uint
{
    None = 0u,
    InvalidTime = 1u,
    YearRange = 2u,
    ClockNotReady = 3u,
    AlarmInvalid = 4u,
    AlarmInPast = 5u,
    BackupOutOfBounds = 6u,
    CalibrationRange = 7u,
    BusIo = 8u,
    Uninitialized = 9u
}

public enum RtcAlarmMode : uint
{
    OnceAt = 1u,
    Match = 2u
}

[Flags]
public enum RtcAlarmMatchMask : uint
{
    None = 0u,
    Second = 1u << 0,
    Minute = 1u << 1,
    Hour = 1u << 2,
    Day = 1u << 3,
    Weekday = 1u << 4,
    Subsecond = 1u << 5
}

[Flags]
public enum RtcEventMask : uint
{
    None = 0u,
    Alarm0 = 1u << 0,
    Alarm1 = 1u << 1,
    Alarm2 = 1u << 2,
    Alarm3 = 1u << 3,
    AllAlarms = Alarm0 | Alarm1 | Alarm2 | Alarm3,
    All = AllAlarms
}

/// <summary>
/// Exact 12-byte blittable UTC Gregorian timestamp mirroring C <c>os_rtc_time</c>.
/// <see cref="Weekday"/> uses ISO-8601 numbering (1 = Monday .. 7 = Sunday).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly unsafe struct RtcTime : IEquatable<RtcTime>
{
    public readonly ushort Year;
    public readonly byte Month;
    public readonly byte Day;
    public readonly byte Hour;
    public readonly byte Minute;
    public readonly byte Second;
    public readonly byte Weekday;
    public readonly uint SubsecondNs;

    public RtcTime(
        ushort year,
        byte month,
        byte day,
        byte hour = 0,
        byte minute = 0,
        byte second = 0,
        uint subsecondNs = 0u,
        byte weekday = 0)
    {
        Year = year;
        Month = month;
        Day = day;
        Hour = hour;
        Minute = minute;
        Second = second;
        Weekday = weekday;
        SubsecondNs = subsecondNs;
    }

    public static bool IsLeapYear(ushort year) => NativeRtc.IsLeapYear(year) != 0;

    public static byte DaysInMonth(ushort year, byte month) => NativeRtc.DaysInMonth(year, month);

    public static byte GetWeekday(ushort year, byte month, byte day) => NativeRtc.Weekday(year, month, day);

    public bool IsValid()
    {
        RtcTime copy = this;
        return NativeRtc.TimeIsValid(&copy) != 0;
    }

    public OsResult TryToUnix(out long unixSeconds, out uint nanoseconds)
    {
        unixSeconds = 0L;
        nanoseconds = 0u;
        RtcTime copy = this;
        long sec = 0L;
        uint nsec = 0u;
        OsResult res = NativeRtc.TimeToUnix(&copy, &sec, &nsec);
        if (res.IsOk)
        {
            unixSeconds = sec;
            nanoseconds = nsec;
        }

        return res;
    }

    public (long UnixSeconds, uint Nanoseconds) ToUnix()
    {
        TryToUnix(out long unixSeconds, out uint nanoseconds).ThrowIfFailed("RtcTime.ToUnix");
        return (unixSeconds, nanoseconds);
    }

    public static OsResult TryFromUnix(long unixSeconds, uint nanoseconds, out RtcTime time)
    {
        time = default;
        RtcTime raw = default;
        OsResult res = NativeRtc.UnixToTime(unixSeconds, nanoseconds, &raw);
        if (res.IsOk)
        {
            time = raw;
        }

        return res;
    }

    public static RtcTime FromUnix(long unixSeconds, uint nanoseconds = 0u)
    {
        TryFromUnix(unixSeconds, nanoseconds, out RtcTime time).ThrowIfFailed("RtcTime.FromUnix");
        return time;
    }

    public DateTime ToDateTimeUtc()
    {
        if (SubsecondNs >= 1_000_000_000u)
        {
            throw new ArgumentOutOfRangeException(nameof(SubsecondNs), "SubsecondNs must be < 1,000,000,000.");
        }

        var dt = new DateTime(Year, Month, Day, Hour, Minute, Second, DateTimeKind.Utc);
        long subsecTicks = SubsecondNs / 100u;
        return subsecTicks == 0L ? dt : dt.AddTicks(subsecTicks);
    }

    public DateTimeOffset ToDateTimeOffsetUtc() => new(ToDateTimeUtc(), TimeSpan.Zero);

    public static RtcTime FromDateTime(DateTime dateTime)
    {
        DateTime utc = dateTime.Kind == DateTimeKind.Local ? dateTime.ToUniversalTime() : DateTime.SpecifyKind(dateTime, DateTimeKind.Utc);
        uint subsecNs = (uint)((utc.Ticks % TimeSpan.TicksPerSecond) * 100L);
        byte isoWeekday = utc.DayOfWeek == DayOfWeek.Sunday ? (byte)7 : (byte)utc.DayOfWeek;
        return new RtcTime(
            checked((ushort)utc.Year),
            (byte)utc.Month,
            (byte)utc.Day,
            (byte)utc.Hour,
            (byte)utc.Minute,
            (byte)utc.Second,
            subsecNs,
            isoWeekday);
    }

    public static RtcTime FromDateTimeOffset(DateTimeOffset dateTimeOffset)
        => FromDateTime(dateTimeOffset.UtcDateTime);

    public bool Equals(RtcTime other)
        => Year == other.Year
           && Month == other.Month
           && Day == other.Day
           && Hour == other.Hour
           && Minute == other.Minute
           && Second == other.Second
           && Weekday == other.Weekday
           && SubsecondNs == other.SubsecondNs;

    public override bool Equals(object? obj) => obj is RtcTime other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(Year, Month, Day, Hour, Minute, Second, Weekday, SubsecondNs);

    public static bool operator ==(RtcTime left, RtcTime right) => left.Equals(right);

    public static bool operator !=(RtcTime left, RtcTime right) => !left.Equals(right);

    public override string ToString()
        => $"{Year:D4}-{Month:D2}-{Day:D2}T{Hour:D2}:{Minute:D2}:{Second:D2}.{SubsecondNs:D9}Z";
}

/// <summary>
/// Exact 20-byte blittable hardware alarm configuration mirroring C <c>os_rtc_alarm_config</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct RtcAlarmConfig : IEquatable<RtcAlarmConfig>
{
    public readonly RtcAlarmMode Mode;
    public readonly RtcAlarmMatchMask MatchMask;
    public readonly RtcTime Time;

    public RtcAlarmConfig(RtcAlarmMode mode, RtcAlarmMatchMask matchMask, RtcTime time)
    {
        Mode = mode;
        MatchMask = matchMask;
        Time = time;
    }

    public static RtcAlarmConfig OnceAt(RtcTime time)
        => new(RtcAlarmMode.OnceAt, RtcAlarmMatchMask.None, time);

    public static RtcAlarmConfig Match(RtcAlarmMatchMask matchMask, RtcTime time)
        => new(RtcAlarmMode.Match, matchMask, time);

    public bool Equals(RtcAlarmConfig other)
        => Mode == other.Mode && MatchMask == other.MatchMask && Time.Equals(other.Time);

    public override bool Equals(object? obj) => obj is RtcAlarmConfig other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Mode, MatchMask, Time);

    public static bool operator ==(RtcAlarmConfig left, RtcAlarmConfig right) => left.Equals(right);

    public static bool operator !=(RtcAlarmConfig left, RtcAlarmConfig right) => !left.Equals(right);

    public override string ToString()
        => $"RtcAlarmConfig(Mode={Mode}, Mask={MatchMask}, Time={Time})";
}

/// <summary>
/// Exact 16-byte blittable alarm trigger event mirroring C <c>os_rtc_alarm_event</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct RtcAlarmEvent : IEquatable<RtcAlarmEvent>
{
    public readonly ulong MonotonicNs;
    public readonly uint Sequence;
    public readonly byte AlarmId;
    private readonly byte _reserved0;
    private readonly byte _reserved1;
    private readonly byte _reserved2;

    public bool Equals(RtcAlarmEvent other)
        => MonotonicNs == other.MonotonicNs
           && Sequence == other.Sequence
           && AlarmId == other.AlarmId;

    public override bool Equals(object? obj) => obj is RtcAlarmEvent other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(MonotonicNs, Sequence, AlarmId);

    public static bool operator ==(RtcAlarmEvent left, RtcAlarmEvent right) => left.Equals(right);

    public static bool operator !=(RtcAlarmEvent left, RtcAlarmEvent right) => !left.Equals(right);

    public override string ToString()
        => $"RtcAlarmEvent(AlarmId={AlarmId}, Seq={Sequence}, MonotonicNs={MonotonicNs})";
}

/// <summary>
/// Exact 32-byte blittable static hardware RTC snapshot mirroring C <c>os_rtc_info</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct RtcInfo : IEquatable<RtcInfo>
{
    public readonly RtcCapabilities Capabilities;
    public readonly RtcClockSource ClockSource;
    public readonly uint ClockHz;
    public readonly uint SubsecondResolutionNs;
    public readonly int MinCalibrationPpb;
    public readonly int MaxCalibrationPpb;
    public readonly ushort MinYear;
    public readonly ushort MaxYear;
    public readonly byte AlarmCount;
    public readonly byte BackupRegCount;
    private readonly byte _syncWallClock;
    private readonly byte _reserved;

    public bool SyncWallClock => _syncWallClock != 0;

    public bool Equals(RtcInfo other)
        => Capabilities == other.Capabilities
           && ClockSource == other.ClockSource
           && ClockHz == other.ClockHz
           && SubsecondResolutionNs == other.SubsecondResolutionNs
           && MinCalibrationPpb == other.MinCalibrationPpb
           && MaxCalibrationPpb == other.MaxCalibrationPpb
           && MinYear == other.MinYear
           && MaxYear == other.MaxYear
           && AlarmCount == other.AlarmCount
           && BackupRegCount == other.BackupRegCount
           && _syncWallClock == other._syncWallClock;

    public override bool Equals(object? obj) => obj is RtcInfo other && Equals(other);

    public override int GetHashCode()
    {
        var hc = new HashCode();
        hc.Add(Capabilities);
        hc.Add(ClockSource);
        hc.Add(ClockHz);
        hc.Add(SubsecondResolutionNs);
        hc.Add(MinCalibrationPpb);
        hc.Add(MaxCalibrationPpb);
        hc.Add(MinYear);
        hc.Add(MaxYear);
        hc.Add(AlarmCount);
        hc.Add(BackupRegCount);
        hc.Add(_syncWallClock);
        return hc.ToHashCode();
    }

    public static bool operator ==(RtcInfo left, RtcInfo right) => left.Equals(right);

    public static bool operator !=(RtcInfo left, RtcInfo right) => !left.Equals(right);

    public override string ToString()
        => $"RtcInfo(Source={ClockSource}, ClockHz={ClockHz}, Alarms={AlarmCount}, BackupRegs={BackupRegCount}, Caps={Capabilities})";
}

/// <summary>
/// Exact 28-byte blittable dynamic RTC status snapshot mirroring C <c>os_rtc_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct RtcState : IEquatable<RtcState>
{
    public readonly uint AlarmArmedMask;
    public readonly uint AlarmFiredMask;
    public readonly uint AlarmFireCount;
    public readonly uint AlarmSequence;
    public readonly uint SetTimeCount;
    public readonly uint ErrorCount;
    private readonly byte _calendarValid;
    private readonly byte _clockFallbackActive;
    public readonly byte OpenSessions;
    private readonly byte _reserved;

    public bool CalendarValid => _calendarValid != 0;

    public bool ClockFallbackActive => _clockFallbackActive != 0;

    public bool Equals(RtcState other)
        => AlarmArmedMask == other.AlarmArmedMask
           && AlarmFiredMask == other.AlarmFiredMask
           && AlarmFireCount == other.AlarmFireCount
           && AlarmSequence == other.AlarmSequence
           && SetTimeCount == other.SetTimeCount
           && ErrorCount == other.ErrorCount
           && _calendarValid == other._calendarValid
           && _clockFallbackActive == other._clockFallbackActive
           && OpenSessions == other.OpenSessions;

    public override bool Equals(object? obj) => obj is RtcState other && Equals(other);

    public override int GetHashCode()
    {
        var hc = new HashCode();
        hc.Add(AlarmArmedMask);
        hc.Add(AlarmFiredMask);
        hc.Add(AlarmFireCount);
        hc.Add(AlarmSequence);
        hc.Add(SetTimeCount);
        hc.Add(ErrorCount);
        hc.Add(_calendarValid);
        hc.Add(_clockFallbackActive);
        hc.Add(OpenSessions);
        return hc.ToHashCode();
    }

    public static bool operator ==(RtcState left, RtcState right) => left.Equals(right);

    public static bool operator !=(RtcState left, RtcState right) => !left.Equals(right);

    public override string ToString()
        => $"RtcState(Valid={CalendarValid}, Armed=0x{AlarmArmedMask:X}, Fired={AlarmFireCount}, AlarmSequence={AlarmSequence}, Errors={ErrorCount})";
}

/// <summary>
/// Managed wrapper for a NuttX Typed Real-Time Clock peripheral (<c>os_rtc</c>).
/// Supports UTC calendar read/write, hardware alarms, battery-backed registers, and PPB calibration.
/// For asynchronous alarm notifications, bind this device to an <see cref="OsWaitset"/>.
/// </summary>
public sealed unsafe class RtcDevice : TypedDeviceBase
{
    public const int MaxAlarms = 4;

    private RtcDevice(uint handle)
        : base(handle)
    {
    }

    public static RtcErrorDetail GetErrorDetail(OsResult result)
        => result.Domain == OsErrorDomain.Rtc ? (RtcErrorDetail)result.Detail : RtcErrorDetail.None;

    public static RtcEventMask AlarmEventBit(int alarmId)
    {
        if ((uint)alarmId >= MaxAlarms)
        {
            throw new ArgumentOutOfRangeException(nameof(alarmId), $"Alarm ID must be in [0..{MaxAlarms - 1}].");
        }

        return (RtcEventMask)(1u << alarmId);
    }

    public static bool IsLeapYear(ushort year) => RtcTime.IsLeapYear(year);

    public static byte DaysInMonth(ushort year, byte month) => RtcTime.DaysInMonth(year, month);

    public static byte GetWeekday(ushort year, byte month, byte day) => RtcTime.GetWeekday(year, month, day);

    public static bool IsValid(in RtcTime time) => time.IsValid();

    public static OsResult TryToUnix(in RtcTime time, out long unixSeconds, out uint nanoseconds)
        => time.TryToUnix(out unixSeconds, out nanoseconds);

    public static (long UnixSeconds, uint Nanoseconds) ToUnix(in RtcTime time) => time.ToUnix();

    public static OsResult TryFromUnix(long unixSeconds, uint nanoseconds, out RtcTime time)
        => RtcTime.TryFromUnix(unixSeconds, nanoseconds, out time);

    public static RtcTime FromUnix(long unixSeconds, uint nanoseconds = 0u)
        => RtcTime.FromUnix(unixSeconds, nanoseconds);

    public static OsResult TryOpen(string path, out RtcDevice? device)
        => DeviceOpenHelper.TryOpenPath(
            path,
            OsErrorDomain.Rtc,
            &NativeRtc.OpenPath,
            &NativeRtc.Close,
            static h => new RtcDevice(h),
            out device);

    public static RtcDevice Open(string path)
        => DeviceOpenHelper.OpenPath(
            path,
            OsErrorDomain.Rtc,
            &NativeRtc.OpenPath,
            &NativeRtc.Close,
            static h => new RtcDevice(h));

    public static OsResult TryOpenAlias(string alias, out RtcDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(
            alias,
            optional,
            OsErrorDomain.Rtc,
            &NativeRtc.Open,
            &NativeRtc.Close,
            static h => new RtcDevice(h),
            out device);

    public static RtcDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(
            alias,
            OsErrorDomain.Rtc,
            &NativeRtc.Open,
            &NativeRtc.Close,
            static h => new RtcDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out RtcDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(
            descriptor,
            OsFamilyKind.Rtc,
            OsErrorDomain.Rtc,
            &NativeRtc.OpenDevice,
            &NativeRtc.Close,
            static h => new RtcDevice(h),
            out device);

    public static RtcDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(
            descriptor,
            OsFamilyKind.Rtc,
            OsErrorDomain.Rtc,
            &NativeRtc.OpenDevice,
            &NativeRtc.Close,
            static h => new RtcDevice(h));

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.Rtc, &NativeRtc.Abort);

    public void Abort()
        => AbortNative(&NativeRtc.Abort, "RtcDevice.Abort");

    public OsResult TryGetInfo(out RtcInfo info)
        => TryQueryNative(OsErrorDomain.Rtc, &NativeRtc.GetInfo, out info);

    public RtcInfo GetInfo()
        => QueryNative<RtcInfo>(&NativeRtc.GetInfo, "RtcDevice.GetInfo");

    public OsResult TryGetState(out RtcState state)
        => TryQueryNative(OsErrorDomain.Rtc, &NativeRtc.GetState, out state);

    public RtcState GetState()
        => QueryNative<RtcState>(&NativeRtc.GetState, "RtcDevice.GetState");

    public OsResult TryGetTime(OsDeadline deadline, out RtcTime time)
        => TryQueryWithDeadline(OsErrorDomain.Rtc, &NativeRtc.GetTime, deadline, out time);

    public OsResult TryGetTime(out RtcTime time)
        => TryGetTime(OsDeadline.Infinite, out time);

    public RtcTime GetTime(OsDeadline deadline)
        => QueryWithDeadline<RtcTime>(&NativeRtc.GetTime, deadline, "RtcDevice.GetTime");

    public RtcTime GetTime() => GetTime(OsDeadline.Infinite);

    public DateTime GetDateTimeUtc(OsDeadline deadline) => GetTime(deadline).ToDateTimeUtc();

    public DateTime GetDateTimeUtc() => GetTime(OsDeadline.Infinite).ToDateTimeUtc();

    public OsResult TrySetTime(in RtcTime time, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Rtc);
        }

        RtcTime copy = time;
        return NativeRtc.SetTime(handle, &copy, deadline);
    }

    public OsResult TrySetTime(in RtcTime time)
        => TrySetTime(in time, OsDeadline.Infinite);

    public void SetTime(in RtcTime time, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TrySetTime(in time, deadline).ThrowIfFailed("RtcDevice.SetTime");
    }

    public void SetTime(in RtcTime time) => SetTime(in time, OsDeadline.Infinite);

    public void SetTime(DateTime dateTime, OsDeadline deadline)
    {
        RtcTime rtcTime = RtcTime.FromDateTime(dateTime);
        SetTime(in rtcTime, deadline);
    }

    public void SetTime(DateTime dateTime) => SetTime(dateTime, OsDeadline.Infinite);

    public void SetTime(DateTimeOffset dateTimeOffset, OsDeadline deadline)
    {
        RtcTime rtcTime = RtcTime.FromDateTimeOffset(dateTimeOffset);
        SetTime(in rtcTime, deadline);
    }

    public void SetTime(DateTimeOffset dateTimeOffset) => SetTime(dateTimeOffset, OsDeadline.Infinite);

    public OsResult TrySetAlarm(byte alarmId, in RtcAlarmConfig config, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Rtc);
        }

        RtcAlarmConfig copy = config;
        return NativeRtc.SetAlarm(handle, alarmId, &copy, deadline);
    }

    public OsResult TrySetAlarm(byte alarmId, in RtcAlarmConfig config)
        => TrySetAlarm(alarmId, in config, OsDeadline.Infinite);

    public void SetAlarm(byte alarmId, in RtcAlarmConfig config, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TrySetAlarm(alarmId, in config, deadline).ThrowIfFailed("RtcDevice.SetAlarm");
    }

    public void SetAlarm(byte alarmId, in RtcAlarmConfig config) => SetAlarm(alarmId, in config, OsDeadline.Infinite);

    public OsResult TryCancelAlarm(byte alarmId, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Rtc);
        }

        return NativeRtc.CancelAlarm(handle, alarmId, deadline);
    }

    public OsResult TryCancelAlarm(byte alarmId)
        => TryCancelAlarm(alarmId, OsDeadline.Infinite);

    public void CancelAlarm(byte alarmId, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryCancelAlarm(alarmId, deadline).ThrowIfFailed("RtcDevice.CancelAlarm");
    }

    public void CancelAlarm(byte alarmId) => CancelAlarm(alarmId, OsDeadline.Infinite);

    public OsResult TryWaitAlarm(RtcEventMask alarmMask, OsDeadline deadline, out RtcAlarmEvent alarmEvent)
    {
        alarmEvent = default;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Rtc);
        }

        RtcAlarmEvent raw = default;
        OsResult res = NativeRtc.WaitAlarm(handle, (uint)alarmMask, &raw, deadline);
        if (res.IsOk)
        {
            alarmEvent = raw;
        }

        return res;
    }

    public OsResult TryWaitAlarm(RtcEventMask alarmMask, out RtcAlarmEvent alarmEvent)
        => TryWaitAlarm(alarmMask, OsDeadline.Infinite, out alarmEvent);

    public RtcAlarmEvent WaitAlarm(RtcEventMask alarmMask, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryWaitAlarm(alarmMask, deadline, out RtcAlarmEvent ev).ThrowIfFailed("RtcDevice.WaitAlarm");
        return ev;
    }

    public RtcAlarmEvent WaitAlarm(RtcEventMask alarmMask) => WaitAlarm(alarmMask, OsDeadline.Infinite);

    public OsResult TryReadBackupRegister(uint index, OsDeadline deadline, out uint value)
    {
        value = 0u;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Rtc);
        }

        uint raw = 0u;
        OsResult res = NativeRtc.BackupRead(handle, index, &raw, deadline);
        if (res.IsOk)
        {
            value = raw;
        }

        return res;
    }

    public OsResult TryReadBackupRegister(uint index, out uint value)
        => TryReadBackupRegister(index, OsDeadline.Infinite, out value);

    public uint ReadBackupRegister(uint index, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryReadBackupRegister(index, deadline, out uint value).ThrowIfFailed("RtcDevice.ReadBackupRegister");
        return value;
    }

    public uint ReadBackupRegister(uint index) => ReadBackupRegister(index, OsDeadline.Infinite);

    public OsResult TryWriteBackupRegister(uint index, uint value, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Rtc);
        }

        return NativeRtc.BackupWrite(handle, index, value, deadline);
    }

    public OsResult TryWriteBackupRegister(uint index, uint value)
        => TryWriteBackupRegister(index, value, OsDeadline.Infinite);

    public void WriteBackupRegister(uint index, uint value, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryWriteBackupRegister(index, value, deadline).ThrowIfFailed("RtcDevice.WriteBackupRegister");
    }

    public void WriteBackupRegister(uint index, uint value)
        => WriteBackupRegister(index, value, OsDeadline.Infinite);

    public OsResult TrySetCalibrationPpb(int ppb, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Rtc);
        }

        return NativeRtc.SetCalibrationPpb(handle, ppb, deadline);
    }

    public OsResult TrySetCalibrationPpb(int ppb)
        => TrySetCalibrationPpb(ppb, OsDeadline.Infinite);

    public void SetCalibrationPpb(int ppb, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TrySetCalibrationPpb(ppb, deadline).ThrowIfFailed("RtcDevice.SetCalibrationPpb");
    }

    public void SetCalibrationPpb(int ppb) => SetCalibrationPpb(ppb, OsDeadline.Infinite);

    public OsResult TryGetCalibrationPpb(OsDeadline deadline, out int ppb)
        => TryQueryWithDeadline(OsErrorDomain.Rtc, &NativeRtc.GetCalibrationPpb, deadline, out ppb);

    public OsResult TryGetCalibrationPpb(out int ppb)
        => TryGetCalibrationPpb(OsDeadline.Infinite, out ppb);

    public int GetCalibrationPpb(OsDeadline deadline)
        => QueryWithDeadline<int>(&NativeRtc.GetCalibrationPpb, deadline, "RtcDevice.GetCalibrationPpb");

    public int GetCalibrationPpb() => GetCalibrationPpb(OsDeadline.Infinite);

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeRtc.Close(handle, deadline);
}
