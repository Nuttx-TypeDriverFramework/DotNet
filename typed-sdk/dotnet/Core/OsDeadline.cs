using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

/// <summary>
/// Blittable 8-byte monotonic deadline mirroring C <c>os_deadline</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct OsDeadline : IEquatable<OsDeadline>
{
    private const ulong MaxFiniteNs = ulong.MaxValue - 1UL;

    public readonly ulong MonotonicNs;

    public OsDeadline(ulong monotonicNs)
    {
        MonotonicNs = monotonicNs;
    }

    public static OsDeadline Infinite => new(ulong.MaxValue);

    public static OsDeadline Immediate => new(0UL);

    public static ulong NowNs() => NativeCore.NowNs();

    public static void SleepMicroseconds(uint us) => NativeCore.SleepUs(us);

    public static OsDeadline AfterMilliseconds(uint ms)
    {
        if (ms == 0u)
        {
            return Immediate;
        }

        ulong nowNs = NowNs();
        ulong addNs = (ulong)ms * 1_000_000UL;
        ulong target = nowNs < MaxFiniteNs - addNs ? nowNs + addNs : MaxFiniteNs;
        return new OsDeadline(target);
    }

    public static OsDeadline FromTimeout(TimeSpan timeout)
    {
        if (timeout == Timeout.InfiniteTimeSpan)
        {
            return Infinite;
        }

        if (timeout <= TimeSpan.Zero)
        {
            return Immediate;
        }

        ulong ticks = (ulong)timeout.Ticks;
        if (ticks > MaxFiniteNs / 100UL)
        {
            return new OsDeadline(MaxFiniteNs);
        }

        ulong addNs = ticks * 100UL;
        ulong nowNs = NowNs();
        ulong target = nowNs < MaxFiniteNs - addNs ? nowNs + addNs : MaxFiniteNs;
        return new OsDeadline(target);
    }

    public bool IsExpired
    {
        get
        {
            if (MonotonicNs == 0UL)
            {
                return true;
            }

            if (MonotonicNs == ulong.MaxValue)
            {
                return false;
            }

            return NowNs() >= MonotonicNs;
        }
    }

    public bool Equals(OsDeadline other) => MonotonicNs == other.MonotonicNs;

    public override bool Equals(object? obj) => obj is OsDeadline other && Equals(other);

    public override int GetHashCode() => MonotonicNs.GetHashCode();

    public static bool operator ==(OsDeadline left, OsDeadline right) => left.Equals(right);

    public static bool operator !=(OsDeadline left, OsDeadline right) => !left.Equals(right);

    public override string ToString()
        => MonotonicNs == ulong.MaxValue
            ? "OsDeadline(Infinite)"
            : MonotonicNs == 0UL
                ? "OsDeadline(Immediate)"
                : $"OsDeadline({MonotonicNs}ns)";
}
