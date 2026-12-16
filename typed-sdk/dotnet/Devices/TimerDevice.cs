using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

[Flags]
public enum TimerCapabilities : uint
{
    None = 0u,
    Periodic = 1u << 0,
    OneShot = 1u << 1,
    Encoder = 1u << 2,
    Capture = 1u << 3,
    CapturePwmIn = 1u << 4,
    Width32Bit = 1u << 5,
    Trgo = 1u << 6,
    All = Periodic | OneShot | Encoder | Capture | CapturePwmIn | Width32Bit | Trgo
}

public enum TimerMode : uint
{
    Periodic = 1u,
    OneShot = 2u,
    Encoder = 3u,
    Capture = 4u
}

public enum TimerTrgo : uint
{
    None = 0u,
    Update = 1u,
    Enable = 2u
}

public enum TimerEncoderScale : uint
{
    None = 0u,
    X1 = 1u,
    X2 = 2u,
    X4 = 4u
}

public enum TimerDirection : uint
{
    Up = 0u,
    Down = 1u
}

public enum TimerCaptureMode : uint
{
    None = 0u,
    Edge = 1u,
    PulseWidth = 2u,
    PwmInput = 3u
}

public enum TimerCaptureEdge : uint
{
    None = 0u,
    Rising = 1u,
    Falling = 2u,
    Both = 3u
}

[Flags]
public enum TimerEventMask : uint
{
    None = 0u,
    Expire = 1u << 0,
    Capture = 1u << 1,
    Overflow = 1u << 2,
    Overcapture = 1u << 3,
    All = Expire | Capture | Overflow | Overcapture
}

public enum TimerErrorDetail : uint
{
    None = 0u,
    ModeMismatch = 1u,
    PeriodRange = 2u,
    Immutable = 3u,
    NoCapture = 4u,
    HwFault = 5u
}

/// <summary>
/// Exact 24-byte blittable event record mirroring C <c>os_timer_event</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct TimerEvent : IEquatable<TimerEvent>
{
    public readonly ulong MonotonicNs;
    public readonly ulong Value;
    public readonly TimerEventMask Events;
    public readonly uint Sequence;

    public bool Equals(TimerEvent other)
        => MonotonicNs == other.MonotonicNs
           && Value == other.Value
           && Events == other.Events
           && Sequence == other.Sequence;

    public override bool Equals(object? obj) => obj is TimerEvent other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(MonotonicNs, Value, Events, Sequence);

    public static bool operator ==(TimerEvent left, TimerEvent right) => left.Equals(right);

    public static bool operator !=(TimerEvent left, TimerEvent right) => !left.Equals(right);

    public override string ToString()
        => $"TimerEvent(Seq={Sequence}, Events={Events}, Value={Value}, MonotonicNs={MonotonicNs})";
}

/// <summary>
/// Exact 24-byte blittable quadrature encoder sample mirroring C <c>os_timer_encoder_sample</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct TimerEncoderSample : IEquatable<TimerEncoderSample>
{
    public readonly long Position;
    public readonly uint RawCounter;
    public readonly TimerDirection Direction;
    public readonly int Wraps;
    public readonly uint OverflowIrqs;

    public bool Equals(TimerEncoderSample other)
        => Position == other.Position
           && RawCounter == other.RawCounter
           && Direction == other.Direction
           && Wraps == other.Wraps
           && OverflowIrqs == other.OverflowIrqs;

    public override bool Equals(object? obj) => obj is TimerEncoderSample other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Position, RawCounter, Direction, Wraps, OverflowIrqs);

    public static bool operator ==(TimerEncoderSample left, TimerEncoderSample right) => left.Equals(right);

    public static bool operator !=(TimerEncoderSample left, TimerEncoderSample right) => !left.Equals(right);

    public override string ToString()
        => $"TimerEncoderSample(Pos={Position}, Raw={RawCounter}, Dir={Direction}, Wraps={Wraps})";
}

/// <summary>
/// Exact 64-byte blittable input capture measurement mirroring C <c>os_timer_capture_sample</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct TimerCaptureSample : IEquatable<TimerCaptureSample>
{
    public readonly ulong TimestampTicks;
    public readonly ulong TimestampNs;
    public readonly ulong PeriodTicks;
    public readonly ulong PeriodNs;
    public readonly ulong PulseTicks;
    public readonly ulong PulseNs;
    public readonly uint DutyPpm;
    public readonly uint Sequence;
    public readonly uint OverflowCount;
    public readonly uint OvercaptureCount;

    public double DutyCycle => DutyPpm / (double)TimerDevice.DutyPpmMax;

    public bool Equals(TimerCaptureSample other)
        => TimestampTicks == other.TimestampTicks
           && TimestampNs == other.TimestampNs
           && PeriodTicks == other.PeriodTicks
           && PeriodNs == other.PeriodNs
           && PulseTicks == other.PulseTicks
           && PulseNs == other.PulseNs
           && DutyPpm == other.DutyPpm
           && Sequence == other.Sequence
           && OverflowCount == other.OverflowCount
           && OvercaptureCount == other.OvercaptureCount;

    public override bool Equals(object? obj) => obj is TimerCaptureSample other && Equals(other);

    public override int GetHashCode()
    {
        var hc = new HashCode();
        hc.Add(TimestampTicks);
        hc.Add(TimestampNs);
        hc.Add(PeriodTicks);
        hc.Add(PeriodNs);
        hc.Add(PulseTicks);
        hc.Add(PulseNs);
        hc.Add(DutyPpm);
        hc.Add(Sequence);
        hc.Add(OverflowCount);
        hc.Add(OvercaptureCount);
        return hc.ToHashCode();
    }

    public static bool operator ==(TimerCaptureSample left, TimerCaptureSample right) => left.Equals(right);

    public static bool operator !=(TimerCaptureSample left, TimerCaptureSample right) => !left.Equals(right);

    public override string ToString()
        => $"TimerCaptureSample(Seq={Sequence}, PeriodNs={PeriodNs}, PulseNs={PulseNs}, DutyPpm={DutyPpm})";
}

/// <summary>
/// Exact 40-byte blittable static hardware timer configuration mirroring C <c>os_timer_info</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct TimerInfo : IEquatable<TimerInfo>
{
    public readonly TimerCapabilities Capabilities;
    public readonly TimerMode DefaultMode;
    public readonly uint TimerClockHz;
    public readonly uint TickHz;
    public readonly uint CounterBits;
    public readonly TimerTrgo Trgo;
    public readonly TimerEncoderScale EncoderScale;
    public readonly TimerCaptureMode CaptureMode;
    public readonly TimerCaptureEdge CaptureEdge;
    public readonly byte CaptureChannel;
    public readonly byte InputFilter;
    public readonly byte InputPrescaler;
    private readonly byte _periodMutable;

    public bool PeriodMutable => _periodMutable != 0;

    public bool Equals(TimerInfo other)
        => Capabilities == other.Capabilities
           && DefaultMode == other.DefaultMode
           && TimerClockHz == other.TimerClockHz
           && TickHz == other.TickHz
           && CounterBits == other.CounterBits
           && Trgo == other.Trgo
           && EncoderScale == other.EncoderScale
           && CaptureMode == other.CaptureMode
           && CaptureEdge == other.CaptureEdge
           && CaptureChannel == other.CaptureChannel
           && InputFilter == other.InputFilter
           && InputPrescaler == other.InputPrescaler
           && _periodMutable == other._periodMutable;

    public override bool Equals(object? obj) => obj is TimerInfo other && Equals(other);

    public override int GetHashCode()
    {
        var hc = new HashCode();
        hc.Add(Capabilities);
        hc.Add(DefaultMode);
        hc.Add(TimerClockHz);
        hc.Add(TickHz);
        hc.Add(CounterBits);
        hc.Add(Trgo);
        hc.Add(EncoderScale);
        hc.Add(CaptureMode);
        hc.Add(CaptureEdge);
        hc.Add(CaptureChannel);
        hc.Add(InputFilter);
        hc.Add(InputPrescaler);
        hc.Add(_periodMutable);
        return hc.ToHashCode();
    }

    public static bool operator ==(TimerInfo left, TimerInfo right) => left.Equals(right);

    public static bool operator !=(TimerInfo left, TimerInfo right) => !left.Equals(right);

    public override string ToString()
        => $"TimerInfo(Mode={DefaultMode}, TickHz={TickHz}, Bits={CounterBits}, Caps={Capabilities})";
}

/// <summary>
/// Exact 56-byte blittable runtime status snapshot mirroring C <c>os_timer_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct TimerState : IEquatable<TimerState>
{
    public readonly ulong DesiredPeriodNs;
    public readonly ulong ActualPeriodNs;
    public readonly ulong EventCount;
    public readonly uint OverflowCount;
    public readonly uint OvercaptureCount;
    public readonly uint ErrorCount;
    public readonly uint EventSequence;
    public readonly TimerMode ActiveMode;
    public readonly uint CancelCount;
    public readonly uint TimeoutCount;
    private readonly byte _running;
    private readonly byte _listenerBound;
    private readonly byte _reserved0;
    private readonly byte _reserved1;

    public bool Running => _running != 0;

    public bool ListenerBound => _listenerBound != 0;

    public bool Equals(TimerState other)
        => DesiredPeriodNs == other.DesiredPeriodNs
           && ActualPeriodNs == other.ActualPeriodNs
           && EventCount == other.EventCount
           && OverflowCount == other.OverflowCount
           && OvercaptureCount == other.OvercaptureCount
           && ErrorCount == other.ErrorCount
           && EventSequence == other.EventSequence
           && ActiveMode == other.ActiveMode
           && CancelCount == other.CancelCount
           && TimeoutCount == other.TimeoutCount
           && _running == other._running
           && _listenerBound == other._listenerBound;

    public override bool Equals(object? obj) => obj is TimerState other && Equals(other);

    public override int GetHashCode()
    {
        var hc = new HashCode();
        hc.Add(DesiredPeriodNs);
        hc.Add(ActualPeriodNs);
        hc.Add(EventCount);
        hc.Add(OverflowCount);
        hc.Add(OvercaptureCount);
        hc.Add(ErrorCount);
        hc.Add(EventSequence);
        hc.Add(ActiveMode);
        hc.Add(CancelCount);
        hc.Add(TimeoutCount);
        hc.Add(_running);
        hc.Add(_listenerBound);
        return hc.ToHashCode();
    }

    public static bool operator ==(TimerState left, TimerState right) => left.Equals(right);

    public static bool operator !=(TimerState left, TimerState right) => !left.Equals(right);

    public override string ToString()
        => $"TimerState(Mode={ActiveMode}, Running={Running}, PeriodNs={ActualPeriodNs}, Events={EventCount}, EventSequence={EventSequence}, Errors={ErrorCount})";
}

/// <summary>
/// Managed wrapper for a NuttX Typed Hardware Timer peripheral (<c>os_timer</c>),
/// supporting Periodic/One-Shot counters, Quadrature Encoder, and Input Capture modes.
/// For asynchronous event notifications, bind this device to an <see cref="OsWaitset"/>.
/// </summary>
public sealed unsafe class TimerDevice : TypedDeviceBase
{
    public const uint DutyPpmMax = 1_000_000u;

    private TimerDevice(uint handle)
        : base(handle)
    {
    }

    public static TimerErrorDetail GetErrorDetail(OsResult result)
        => result.Domain == OsErrorDomain.Timer ? (TimerErrorDetail)result.Detail : TimerErrorDetail.None;

    public static OsResult TryOpen(string path, out TimerDevice? device)
        => DeviceOpenHelper.TryOpenPath(
            path,
            OsErrorDomain.Timer,
            &NativeTimer.OpenPath,
            &NativeTimer.Close,
            static h => new TimerDevice(h),
            out device);

    public static TimerDevice Open(string path)
        => DeviceOpenHelper.OpenPath(
            path,
            OsErrorDomain.Timer,
            &NativeTimer.OpenPath,
            &NativeTimer.Close,
            static h => new TimerDevice(h));

    public static OsResult TryOpenAlias(string alias, out TimerDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(
            alias,
            optional,
            OsErrorDomain.Timer,
            &NativeTimer.Open,
            &NativeTimer.Close,
            static h => new TimerDevice(h),
            out device);

    public static TimerDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(
            alias,
            OsErrorDomain.Timer,
            &NativeTimer.Open,
            &NativeTimer.Close,
            static h => new TimerDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out TimerDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(
            descriptor,
            OsFamilyKind.Timer,
            OsErrorDomain.Timer,
            &NativeTimer.OpenDevice,
            &NativeTimer.Close,
            static h => new TimerDevice(h),
            out device);

    public static TimerDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(
            descriptor,
            OsFamilyKind.Timer,
            OsErrorDomain.Timer,
            &NativeTimer.OpenDevice,
            &NativeTimer.Close,
            static h => new TimerDevice(h));

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.Timer, &NativeTimer.Abort);

    public void Abort()
        => AbortNative(&NativeTimer.Abort, "TimerDevice.Abort");

    public OsResult TryGetInfo(out TimerInfo info)
        => TryQueryNative(OsErrorDomain.Timer, &NativeTimer.GetInfo, out info);

    public TimerInfo GetInfo()
        => QueryNative<TimerInfo>(&NativeTimer.GetInfo, "TimerDevice.GetInfo");

    public OsResult TryGetState(out TimerState state)
        => TryQueryNative(OsErrorDomain.Timer, &NativeTimer.GetState, out state);

    public TimerState GetState()
        => QueryNative<TimerState>(&NativeTimer.GetState, "TimerDevice.GetState");

    public OsResult TryStart()
        => TryInvokeNative(OsErrorDomain.Timer, &NativeTimer.Start);

    public void Start()
        => InvokeNative(&NativeTimer.Start, "TimerDevice.Start");

    public OsResult TryStop()
        => TryInvokeNative(OsErrorDomain.Timer, &NativeTimer.Stop);

    public void Stop()
        => InvokeNative(&NativeTimer.Stop, "TimerDevice.Stop");

    public OsResult TryGetCounter(out ulong ticks, out ulong nanoseconds)
    {
        ticks = 0UL;
        nanoseconds = 0UL;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Timer);
        }

        ulong rawTicks = 0UL;
        ulong rawNs = 0UL;
        OsResult res = NativeTimer.GetCounter(handle, &rawTicks, &rawNs);
        if (res.IsOk)
        {
            ticks = rawTicks;
            nanoseconds = rawNs;
        }

        return res;
    }

    public (ulong Ticks, ulong Nanoseconds) GetCounter()
    {
        _ = GetHandleOrThrow();
        TryGetCounter(out ulong ticks, out ulong nanoseconds).ThrowIfFailed("TimerDevice.GetCounter");
        return (ticks, nanoseconds);
    }

    public OsResult TryStartPeriodic(ulong periodNs)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Timer);
        }

        return NativeTimer.StartPeriodic(handle, periodNs);
    }

    public void StartPeriodic(ulong periodNs)
    {
        _ = GetHandleOrThrow();
        TryStartPeriodic(periodNs).ThrowIfFailed("TimerDevice.StartPeriodic");
    }

    public OsResult TryStartOneShot(ulong delayNs)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Timer);
        }

        return NativeTimer.StartOneShot(handle, delayNs);
    }

    public void StartOneShot(ulong delayNs)
    {
        _ = GetHandleOrThrow();
        TryStartOneShot(delayNs).ThrowIfFailed("TimerDevice.StartOneShot");
    }

    public OsResult TrySetPeriodNs(ulong periodNs)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Timer);
        }

        return NativeTimer.SetPeriodNs(handle, periodNs);
    }

    public void SetPeriodNs(ulong periodNs)
    {
        _ = GetHandleOrThrow();
        TrySetPeriodNs(periodNs).ThrowIfFailed("TimerDevice.SetPeriodNs");
    }

    public OsResult TryWait(OsDeadline deadline, out TimerEvent timerEvent)
        => TryQueryWithDeadline(OsErrorDomain.Timer, &NativeTimer.Wait, deadline, out timerEvent);

    public OsResult TryWait(out TimerEvent timerEvent)
        => TryWait(OsDeadline.Infinite, out timerEvent);

    public TimerEvent Wait(OsDeadline deadline)
        => QueryWithDeadline<TimerEvent>(&NativeTimer.Wait, deadline, "TimerDevice.Wait");

    public TimerEvent Wait() => Wait(OsDeadline.Infinite);

    public OsResult TryReadEncoder(out TimerEncoderSample sample)
        => TryQueryNative(OsErrorDomain.Timer, &NativeTimer.EncoderRead, out sample);

    public TimerEncoderSample ReadEncoder()
        => QueryNative<TimerEncoderSample>(&NativeTimer.EncoderRead, "TimerDevice.ReadEncoder");

    public OsResult TryResetEncoder(long initialPosition = 0L)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Timer);
        }

        return NativeTimer.EncoderReset(handle, initialPosition);
    }

    public void ResetEncoder(long initialPosition = 0L)
    {
        _ = GetHandleOrThrow();
        TryResetEncoder(initialPosition).ThrowIfFailed("TimerDevice.ResetEncoder");
    }

    public OsResult TryReadCapture(out TimerCaptureSample sample)
        => TryQueryNative(OsErrorDomain.Timer, &NativeTimer.CaptureRead, out sample);

    public TimerCaptureSample ReadCapture()
        => QueryNative<TimerCaptureSample>(&NativeTimer.CaptureRead, "TimerDevice.ReadCapture");

    public OsResult TryWaitCapture(OsDeadline deadline, out TimerCaptureSample sample)
        => TryQueryWithDeadline(OsErrorDomain.Timer, &NativeTimer.CaptureWait, deadline, out sample);

    public OsResult TryWaitCapture(out TimerCaptureSample sample)
        => TryWaitCapture(OsDeadline.Infinite, out sample);

    public TimerCaptureSample WaitCapture(OsDeadline deadline)
        => QueryWithDeadline<TimerCaptureSample>(&NativeTimer.CaptureWait, deadline, "TimerDevice.WaitCapture");

    public TimerCaptureSample WaitCapture() => WaitCapture(OsDeadline.Infinite);

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeTimer.Close(handle, deadline);
}
