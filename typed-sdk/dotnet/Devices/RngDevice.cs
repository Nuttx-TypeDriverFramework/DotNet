using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

[Flags]
public enum RngCapabilities : uint
{
    None = 0u,
    Trng = 1u << 0,
    HealthMonitor = 1u << 1,
    ClockMonitor = 1u << 2,
    FipsConditioned = 1u << 3
}

public enum RngErrorDetail : uint
{
    None = 0u,
    SeedError = 1u,
    ClockError = 2u,
    HwFault = 3u,
    RecoverFail = 4u
}

/// <summary>
/// Exact 16-byte blittable static hardware RNG snapshot mirroring C <c>os_rng_info</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct RngInfo : IEquatable<RngInfo>
{
    public readonly RngCapabilities Capabilities;
    public readonly uint ClockHz;
    public readonly uint WordBytes;
    public readonly uint SliceBytes;

    public bool Equals(RngInfo other)
        => Capabilities == other.Capabilities
           && ClockHz == other.ClockHz
           && WordBytes == other.WordBytes
           && SliceBytes == other.SliceBytes;

    public override bool Equals(object? obj) => obj is RngInfo other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Capabilities, ClockHz, WordBytes, SliceBytes);

    public static bool operator ==(RngInfo left, RngInfo right) => left.Equals(right);

    public static bool operator !=(RngInfo left, RngInfo right) => !left.Equals(right);

    public override string ToString()
        => $"RngInfo(ClockHz={ClockHz}, Word={WordBytes}B, Slice={SliceBytes}B, Caps={Capabilities})";
}

/// <summary>
/// Exact 48-byte blittable runtime RNG telemetry snapshot mirroring C <c>os_rng_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct RngState : IEquatable<RngState>
{
    public readonly ulong TotalBytes;
    public readonly ulong OpCount;
    public readonly ulong SliceCount;
    public readonly uint OpenSessions;
    public readonly uint SeedErrorCount;
    public readonly uint ClockErrorCount;
    public readonly uint ErrorCount;
    public readonly uint CancelCount;
    public readonly uint TimeoutCount;

    public bool Equals(RngState other)
        => TotalBytes == other.TotalBytes
           && OpCount == other.OpCount
           && SliceCount == other.SliceCount
           && OpenSessions == other.OpenSessions
           && SeedErrorCount == other.SeedErrorCount
           && ClockErrorCount == other.ClockErrorCount
           && ErrorCount == other.ErrorCount
           && CancelCount == other.CancelCount
           && TimeoutCount == other.TimeoutCount;

    public override bool Equals(object? obj) => obj is RngState other && Equals(other);

    public override int GetHashCode()
    {
        var hc = new HashCode();
        hc.Add(TotalBytes);
        hc.Add(OpCount);
        hc.Add(SliceCount);
        hc.Add(OpenSessions);
        hc.Add(SeedErrorCount);
        hc.Add(ClockErrorCount);
        hc.Add(ErrorCount);
        hc.Add(CancelCount);
        hc.Add(TimeoutCount);
        return hc.ToHashCode();
    }

    public static bool operator ==(RngState left, RngState right) => left.Equals(right);

    public static bool operator !=(RngState left, RngState right) => !left.Equals(right);

    public override string ToString()
        => $"RngState(Bytes={TotalBytes}, Ops={OpCount}, SeedErr={SeedErrorCount}, ClkErr={ClockErrorCount}, Errors={ErrorCount})";
}

/// <summary>
/// Managed wrapper for a NuttX Typed Hardware Random Number Generator (<c>os_rng</c>).
/// Guarantees fail-closed zeroization of output buffers on any non-OK fill.
/// </summary>
public sealed unsafe class RngDevice : TypedDeviceBase
{
    private RngDevice(uint handle)
        : base(handle)
    {
    }

    public static RngErrorDetail GetErrorDetail(OsResult result)
        => result.Domain == OsErrorDomain.Rng ? (RngErrorDetail)result.Detail : RngErrorDetail.None;

    public static OsResult TryOpen(string path, out RngDevice? device)
        => DeviceOpenHelper.TryOpenPath(
            path,
            OsErrorDomain.Rng,
            &NativeRng.OpenPath,
            &NativeRng.Close,
            static h => new RngDevice(h),
            out device);

    public static RngDevice Open(string path)
        => DeviceOpenHelper.OpenPath(
            path,
            OsErrorDomain.Rng,
            &NativeRng.OpenPath,
            &NativeRng.Close,
            static h => new RngDevice(h));

    public static OsResult TryOpenAlias(string alias, out RngDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(
            alias,
            optional,
            OsErrorDomain.Rng,
            &NativeRng.Open,
            &NativeRng.Close,
            static h => new RngDevice(h),
            out device);

    public static RngDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(
            alias,
            OsErrorDomain.Rng,
            &NativeRng.Open,
            &NativeRng.Close,
            static h => new RngDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out RngDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(
            descriptor,
            OsFamilyKind.Rng,
            OsErrorDomain.Rng,
            &NativeRng.OpenDevice,
            &NativeRng.Close,
            static h => new RngDevice(h),
            out device);

    public static RngDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(
            descriptor,
            OsFamilyKind.Rng,
            OsErrorDomain.Rng,
            &NativeRng.OpenDevice,
            &NativeRng.Close,
            static h => new RngDevice(h));

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.Rng, &NativeRng.Abort);

    public void Abort()
        => AbortNative(&NativeRng.Abort, "RngDevice.Abort");

    public OsResult TryGetInfo(out RngInfo info)
        => TryQueryNative(OsErrorDomain.Rng, &NativeRng.GetInfo, out info);

    public RngInfo GetInfo()
        => QueryNative<RngInfo>(&NativeRng.GetInfo, "RngDevice.GetInfo");

    public OsResult TryGetState(out RngState state)
        => TryQueryNative(OsErrorDomain.Rng, &NativeRng.GetState, out state);

    public RngState GetState()
        => QueryNative<RngState>(&NativeRng.GetState, "RngDevice.GetState");

    public OsResult TryFill(Span<byte> destination, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            destination.Clear();
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Rng);
        }

        fixed (byte* bufPtr = destination)
        {
            return NativeRng.Fill(handle, bufPtr, (nuint)destination.Length, deadline);
        }
    }

    public OsResult TryFill(Span<byte> destination)
        => TryFill(destination, OsDeadline.Infinite);

    public void Fill(Span<byte> destination, OsDeadline deadline)
    {
        if (!TryGetHandle(out _))
        {
            destination.Clear();
            throw new ObjectDisposedException(nameof(RngDevice));
        }

        TryFill(destination, deadline).ThrowIfFailed("RngDevice.Fill");
    }

    public void Fill(Span<byte> destination) => Fill(destination, OsDeadline.Infinite);

    public byte[] GetBytes(int count, OsDeadline deadline)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (count == 0)
        {
            _ = GetHandleOrThrow();
            return Array.Empty<byte>();
        }

        byte[] buffer = new byte[count];
        Fill(buffer, deadline);
        return buffer;
    }

    public byte[] GetBytes(int count) => GetBytes(count, OsDeadline.Infinite);

    public OsResult TryReadUInt32(OsDeadline deadline, out uint value)
        => TryQueryWithDeadline(OsErrorDomain.Rng, &NativeRng.ReadU32, deadline, out value);

    public OsResult TryReadUInt32(out uint value)
        => TryReadUInt32(OsDeadline.Infinite, out value);

    public uint ReadUInt32(OsDeadline deadline)
        => QueryWithDeadline<uint>(&NativeRng.ReadU32, deadline, "RngDevice.ReadUInt32");

    public uint ReadUInt32() => ReadUInt32(OsDeadline.Infinite);

    public OsResult TryReadUInt64(OsDeadline deadline, out ulong value)
        => TryQueryWithDeadline(OsErrorDomain.Rng, &NativeRng.ReadU64, deadline, out value);

    public OsResult TryReadUInt64(out ulong value)
        => TryReadUInt64(OsDeadline.Infinite, out value);

    public ulong ReadUInt64(OsDeadline deadline)
        => QueryWithDeadline<ulong>(&NativeRng.ReadU64, deadline, "RngDevice.ReadUInt64");

    public ulong ReadUInt64() => ReadUInt64(OsDeadline.Infinite);

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeRng.Close(handle, deadline);
}
