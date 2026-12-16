using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

public enum PwmPolarity : uint
{
    ActiveHigh = 0u,
    ActiveLow = 1u
}

public enum PwmIdleLevel : uint
{
    Low = 0u,
    High = 1u
}

/// <summary>
/// Blittable 16-byte static PWM capability snapshot mirroring C <c>os_pwm_info</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct PwmInfo : IEquatable<PwmInfo>
{
    public readonly uint TimerClockHz;
    public readonly PwmPolarity Polarity;
    public readonly PwmIdleLevel IdleLevel;
    private readonly byte _periodMutable;

    public bool PeriodMutable => _periodMutable != 0;

    public bool Equals(PwmInfo other)
        => TimerClockHz == other.TimerClockHz
           && Polarity == other.Polarity
           && IdleLevel == other.IdleLevel
           && _periodMutable == other._periodMutable;

    public override bool Equals(object? obj) => obj is PwmInfo other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(TimerClockHz, Polarity, IdleLevel, _periodMutable);

    public static bool operator ==(PwmInfo left, PwmInfo right) => left.Equals(right);

    public static bool operator !=(PwmInfo left, PwmInfo right) => !left.Equals(right);

    public override string ToString()
        => $"PwmInfo(Clk={TimerClockHz}Hz, Polarity={Polarity}, Idle={IdleLevel}, PeriodMutable={PeriodMutable})";
}

/// <summary>
/// Blittable 32-byte dynamic PWM state snapshot mirroring C <c>os_pwm_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct PwmState : IEquatable<PwmState>
{
    public readonly ulong ActualPeriodNs;
    public readonly ulong ActualPulseNs;
    public readonly uint ActualDutyPpm;
    public readonly uint ResolutionSteps;
    private readonly byte _running;

    public bool Running => _running != 0;

    public bool Equals(PwmState other)
        => ActualPeriodNs == other.ActualPeriodNs
           && ActualPulseNs == other.ActualPulseNs
           && ActualDutyPpm == other.ActualDutyPpm
           && ResolutionSteps == other.ResolutionSteps
           && _running == other._running;

    public override bool Equals(object? obj) => obj is PwmState other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(ActualPeriodNs, ActualPulseNs, ActualDutyPpm, ResolutionSteps, _running);

    public static bool operator ==(PwmState left, PwmState right) => left.Equals(right);

    public static bool operator !=(PwmState left, PwmState right) => !left.Equals(right);

    public override string ToString()
        => $"PwmState(Period={ActualPeriodNs}ns, Pulse={ActualPulseNs}ns, Duty={ActualDutyPpm}ppm, Running={Running})";
}

/// <summary>
/// Managed wrapper for a NuttX Typed PWM channel session (<c>os_pwm</c>).
/// </summary>
public sealed unsafe class PwmDevice : TypedDeviceBase
{
    public const uint DutyPpmMax = 1_000_000u;

    private PwmDevice(uint handle)
        : base(handle)
    {
    }

    public static OsResult TryOpen(string path, out PwmDevice? device)
        => DeviceOpenHelper.TryOpenPath(path, OsErrorDomain.Pwm, &NativePwm.OpenPath, &NativePwm.Close, static h => new PwmDevice(h), out device);

    public static PwmDevice Open(string path)
        => DeviceOpenHelper.OpenPath(path, OsErrorDomain.Pwm, &NativePwm.OpenPath, &NativePwm.Close, static h => new PwmDevice(h));

    public static OsResult TryOpenAlias(string alias, out PwmDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(alias, optional, OsErrorDomain.Pwm, &NativePwm.Open, &NativePwm.Close, static h => new PwmDevice(h), out device);

    public static PwmDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(alias, OsErrorDomain.Pwm, &NativePwm.Open, &NativePwm.Close, static h => new PwmDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out PwmDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(descriptor, OsFamilyKind.Pwm, OsErrorDomain.Pwm, &NativePwm.OpenDevice, &NativePwm.Close, static h => new PwmDevice(h), out device);

    public static PwmDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(descriptor, OsFamilyKind.Pwm, OsErrorDomain.Pwm, &NativePwm.OpenDevice, &NativePwm.Close, static h => new PwmDevice(h));

    public OsResult TryStart()
        => TryInvokeNative(OsErrorDomain.Pwm, &NativePwm.Start);

    public void Start()
        => InvokeNative(&NativePwm.Start, "PwmDevice.Start");

    public OsResult TryStop()
        => TryInvokeNative(OsErrorDomain.Pwm, &NativePwm.Stop);

    public void Stop()
        => InvokeNative(&NativePwm.Stop, "PwmDevice.Stop");

    public OsResult TrySetDutyPpm(uint dutyPpm)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Pwm);
        }

        return NativePwm.SetDutyPpm(handle, dutyPpm);
    }

    public void SetDutyPpm(uint dutyPpm)
    {
        _ = GetHandleOrThrow();
        TrySetDutyPpm(dutyPpm).ThrowIfFailed("PwmDevice.SetDutyPpm");
    }

    public OsResult TrySetPulseNs(ulong pulseNs)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Pwm);
        }

        return NativePwm.SetPulseNs(handle, pulseNs);
    }

    public void SetPulseNs(ulong pulseNs)
    {
        _ = GetHandleOrThrow();
        TrySetPulseNs(pulseNs).ThrowIfFailed("PwmDevice.SetPulseNs");
    }

    public OsResult TrySetPeriodDuty(ulong periodNs, uint dutyPpm)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Pwm);
        }

        return NativePwm.SetPeriodDuty(handle, periodNs, dutyPpm);
    }

    public void SetPeriodDuty(ulong periodNs, uint dutyPpm)
    {
        _ = GetHandleOrThrow();
        TrySetPeriodDuty(periodNs, dutyPpm).ThrowIfFailed("PwmDevice.SetPeriodDuty");
    }

    public OsResult TrySetPeriodPulse(ulong periodNs, ulong pulseNs)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Pwm);
        }

        return NativePwm.SetPeriodPulse(handle, periodNs, pulseNs);
    }

    public void SetPeriodPulse(ulong periodNs, ulong pulseNs)
    {
        _ = GetHandleOrThrow();
        TrySetPeriodPulse(periodNs, pulseNs).ThrowIfFailed("PwmDevice.SetPeriodPulse");
    }

    public OsResult TryGetInfo(out PwmInfo info)
        => TryQueryNative(OsErrorDomain.Pwm, &NativePwm.GetInfo, out info);

    public PwmInfo GetInfo()
        => QueryNative<PwmInfo>(&NativePwm.GetInfo, "PwmDevice.GetInfo");

    public OsResult TryGetState(out PwmState state)
        => TryQueryNative(OsErrorDomain.Pwm, &NativePwm.GetState, out state);

    public PwmState GetState()
        => QueryNative<PwmState>(&NativePwm.GetState, "PwmDevice.GetState");

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativePwm.Close(handle, deadline);
}
