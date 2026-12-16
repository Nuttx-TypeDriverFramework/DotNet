using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

[Flags]
public enum EthEventMask : uint
{
    None = 0u,
    LinkUp = 1u << 0,
    LinkDown = 1u << 1,
    All = LinkUp | LinkDown
}

/// <summary>
/// Immutable static Ethernet interface and PHY configuration snapshot mirroring C <c>os_eth_info</c>.
/// </summary>
public readonly record struct EthInfo(
    string InterfaceName,
    MacAddress Mac,
    byte PhyAddress,
    bool Rmii,
    uint PhyId,
    ushort Mtu,
    byte TxDescriptorCount,
    byte RxDescriptorCount)
{
    internal static unsafe EthInfo FromNative(in NativeEthInfo raw)
    {
        fixed (byte* ifNamePtr = raw.IfName)
        fixed (byte* macPtr = raw.Mac)
        {
            return new EthInfo(
                NativeStringHelper.DecodeFixedUtf8(ifNamePtr, 16),
                new MacAddress(macPtr),
                raw.PhyAddr,
                raw.Rmii != 0,
                raw.PhyId,
                raw.Mtu,
                raw.TxDescCount,
                raw.RxDescCount);
        }
    }
}

/// <summary>
/// Blittable dynamic Ethernet link status and traffic counters mirroring C <c>os_eth_state</c> (56 B).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct EthState : IEquatable<EthState>
{
    private readonly byte _ifUp;
    private readonly byte _linkUp;
    private readonly byte _fullDuplex;
    public readonly ushort SpeedMbps;
    public readonly ulong RxFrames;
    public readonly ulong RxBytes;
    public readonly ulong TxFrames;
    public readonly ulong TxBytes;
    public readonly uint RxDrops;
    public readonly uint TxErrors;
    public readonly uint LinkChanges;

    public bool IfUp => _ifUp != 0;

    public bool LinkUp => _linkUp != 0;

    public bool FullDuplex => _fullDuplex != 0;

    public bool Equals(EthState other)
        => _ifUp == other._ifUp
           && _linkUp == other._linkUp
           && _fullDuplex == other._fullDuplex
           && SpeedMbps == other.SpeedMbps
           && RxFrames == other.RxFrames
           && RxBytes == other.RxBytes
           && TxFrames == other.TxFrames
           && TxBytes == other.TxBytes
           && RxDrops == other.RxDrops
           && TxErrors == other.TxErrors
           && LinkChanges == other.LinkChanges;

    public override bool Equals(object? obj) => obj is EthState other && Equals(other);

    public override int GetHashCode()
    {
        var hc = new HashCode();
        hc.Add(_ifUp);
        hc.Add(_linkUp);
        hc.Add(_fullDuplex);
        hc.Add(SpeedMbps);
        hc.Add(RxFrames);
        hc.Add(RxBytes);
        hc.Add(TxFrames);
        hc.Add(TxBytes);
        hc.Add(RxDrops);
        hc.Add(TxErrors);
        hc.Add(LinkChanges);
        return hc.ToHashCode();
    }

    public static bool operator ==(EthState left, EthState right) => left.Equals(right);

    public static bool operator !=(EthState left, EthState right) => !left.Equals(right);

    public override string ToString()
        => $"EthState(IfUp={IfUp}, LinkUp={LinkUp}, {SpeedMbps}Mbps {(FullDuplex ? "FD" : "HD")})";
}

/// <summary>
/// Managed observational and MDIO diagnostic wrapper for a NuttX Typed Ethernet controller (<c>os_eth</c>).
/// Opening or closing this handle does not disrupt NuttX netdev traffic.
/// For link-up/link-down notifications, bind this device to an <see cref="OsWaitset"/>.
/// </summary>
public sealed unsafe class EthDevice : TypedDeviceBase
{
    private EthDevice(uint handle)
        : base(handle)
    {
    }

    public static OsResult TryOpen(string path, out EthDevice? device)
        => DeviceOpenHelper.TryOpenPath(
            path,
            OsErrorDomain.Net,
            &NativeEth.OpenPath,
            &NativeEth.Close,
            static h => new EthDevice(h),
            out device);

    public static EthDevice Open(string path)
        => DeviceOpenHelper.OpenPath(
            path,
            OsErrorDomain.Net,
            &NativeEth.OpenPath,
            &NativeEth.Close,
            static h => new EthDevice(h));

    public static OsResult TryOpenAlias(string alias, out EthDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(
            alias,
            optional,
            OsErrorDomain.Net,
            &NativeEth.Open,
            &NativeEth.Close,
            static h => new EthDevice(h),
            out device);

    public static EthDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(
            alias,
            OsErrorDomain.Net,
            &NativeEth.Open,
            &NativeEth.Close,
            static h => new EthDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out EthDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(
            descriptor,
            OsFamilyKind.Eth,
            OsErrorDomain.Net,
            &NativeEth.OpenDevice,
            &NativeEth.Close,
            static h => new EthDevice(h),
            out device);

    public static EthDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(
            descriptor,
            OsFamilyKind.Eth,
            OsErrorDomain.Net,
            &NativeEth.OpenDevice,
            &NativeEth.Close,
            static h => new EthDevice(h));

    public OsResult TryGetInfo(out EthInfo info)
    {
        OsResult res = TryQueryNative(OsErrorDomain.Net, &NativeEth.GetInfo, out NativeEthInfo raw);
        info = res.IsOk ? EthInfo.FromNative(in raw) : default;
        return res;
    }

    public EthInfo GetInfo()
        => EthInfo.FromNative(QueryNative<NativeEthInfo>(&NativeEth.GetInfo, "EthDevice.GetInfo"));

    public OsResult TryGetState(out EthState state)
        => TryQueryNative(OsErrorDomain.Net, &NativeEth.GetState, out state);

    public EthState GetState()
        => QueryNative<EthState>(&NativeEth.GetState, "EthDevice.GetState");

    public OsResult TryReadPhy(byte register, out ushort value)
    {
        value = 0;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Net);
        }

        ushort raw = 0;
        OsResult res = NativeEth.PhyRead(handle, register, &raw);
        if (res.IsOk)
        {
            value = raw;
        }

        return res;
    }

    public ushort ReadPhy(byte register)
    {
        _ = GetHandleOrThrow();
        TryReadPhy(register, out ushort value).ThrowIfFailed("EthDevice.ReadPhy");
        return value;
    }

    public OsResult TryWritePhy(byte register, ushort value)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Net);
        }

        return NativeEth.PhyWrite(handle, register, value);
    }

    public void WritePhy(byte register, ushort value)
    {
        _ = GetHandleOrThrow();
        TryWritePhy(register, value).ThrowIfFailed("EthDevice.WritePhy");
    }

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeEth.Close(handle, deadline);
}
