using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

[Flags]
public enum UsbNetEventMask : uint
{
    None = 0,
    LinkUp = 1u << 0,
    LinkDown = 1u << 1,
    All = LinkUp | LinkDown
}

/// <summary>
/// Static USB CDC-NCM network interface configuration snapshot.
/// </summary>
public readonly record struct UsbNetInfo(
    string InterfaceName,
    MacAddress Mac,
    ushort Mtu,
    uint NtbInMaxBytes,
    uint NtbOutMaxBytes)
{
    public override string ToString()
        => $"UsbNetInfo(If={InterfaceName}, MAC={Mac}, MTU={Mtu})";

    internal static unsafe UsbNetInfo FromNative(in NativeUsbNetInfo raw)
    {
        fixed (byte* ifnamePtr = raw.IfName)
        fixed (byte* macPtr = raw.Mac)
        {
            return new UsbNetInfo(
                InterfaceName: NativeStringHelper.DecodeFixedUtf8(ifnamePtr, 16),
                Mac: new MacAddress(macPtr),
                Mtu: raw.Mtu,
                NtbInMaxBytes: raw.NtbInMaxBytes,
                NtbOutMaxBytes: raw.NtbOutMaxBytes);
        }
    }
}

/// <summary>
/// Dynamic 80-byte USB CDC-NCM link status and traffic counters snapshot mirroring C <c>os_usb_net_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct UsbNetState : IEquatable<UsbNetState>
{
    private readonly byte _configured;
    private readonly byte _linkUp;
    private readonly byte _netdevRegistered;
    public readonly ushort ActiveMaxPacketSize;
    public readonly uint ActiveNtbInMax;
    public readonly ulong RxFrames;
    public readonly ulong RxBytes;
    public readonly ulong TxFrames;
    public readonly ulong TxBytes;
    public readonly uint RxNtbCount;
    public readonly uint TxNtbCount;
    public readonly uint RxMalformedNtb;
    public readonly uint RxDroppedFrames;
    public readonly uint TxDroppedFrames;
    public readonly uint TxBusyCount;
    public readonly uint LinkChanges;

    public bool Configured => _configured != 0;

    public bool LinkUp => _linkUp != 0;

    public bool NetdevRegistered => _netdevRegistered != 0;

    public bool Equals(UsbNetState other)
        => _configured == other._configured
           && _linkUp == other._linkUp
           && _netdevRegistered == other._netdevRegistered
           && ActiveMaxPacketSize == other.ActiveMaxPacketSize
           && ActiveNtbInMax == other.ActiveNtbInMax
           && RxFrames == other.RxFrames
           && RxBytes == other.RxBytes
           && TxFrames == other.TxFrames
           && TxBytes == other.TxBytes
           && RxNtbCount == other.RxNtbCount
           && TxNtbCount == other.TxNtbCount
           && RxMalformedNtb == other.RxMalformedNtb
           && RxDroppedFrames == other.RxDroppedFrames
           && TxDroppedFrames == other.TxDroppedFrames
           && TxBusyCount == other.TxBusyCount
           && LinkChanges == other.LinkChanges;

    public override bool Equals(object? obj) => obj is UsbNetState other && Equals(other);

    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(_configured);
        hash.Add(_linkUp);
        hash.Add(_netdevRegistered);
        hash.Add(ActiveMaxPacketSize);
        hash.Add(ActiveNtbInMax);
        hash.Add(RxFrames);
        hash.Add(RxBytes);
        hash.Add(TxFrames);
        hash.Add(TxBytes);
        hash.Add(RxNtbCount);
        hash.Add(TxNtbCount);
        hash.Add(RxMalformedNtb);
        hash.Add(RxDroppedFrames);
        hash.Add(TxDroppedFrames);
        hash.Add(TxBusyCount);
        hash.Add(LinkChanges);
        return hash.ToHashCode();
    }

    public static bool operator ==(UsbNetState left, UsbNetState right) => left.Equals(right);

    public static bool operator !=(UsbNetState left, UsbNetState right) => !left.Equals(right);

    public override string ToString()
        => $"UsbNetState(Configured={Configured}, LinkUp={LinkUp}, RxFrames={RxFrames}, TxFrames={TxFrames})";
}

/// <summary>
/// Typed USB CDC-NCM network device wrapper for C <c>os_usb_net</c>.
/// </summary>
public sealed unsafe class UsbNetDevice : TypedDeviceBase
{
    private UsbNetDevice(uint handle)
        : base(handle)
    {
    }

    public static OsResult TryOpen(string path, out UsbNetDevice? device)
        => DeviceOpenHelper.TryOpenPath(
            path,
            OsErrorDomain.Usb,
            &NativeUsbNet.OpenPath,
            &NativeUsbNet.Close,
            static h => new UsbNetDevice(h),
            out device);

    public static UsbNetDevice Open(string path)
        => DeviceOpenHelper.OpenPath(
            path,
            OsErrorDomain.Usb,
            &NativeUsbNet.OpenPath,
            &NativeUsbNet.Close,
            static h => new UsbNetDevice(h));

    public static OsResult TryOpenAlias(string alias, out UsbNetDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(
            alias,
            optional,
            OsErrorDomain.Usb,
            &NativeUsbNet.Open,
            &NativeUsbNet.Close,
            static h => new UsbNetDevice(h),
            out device);

    public static UsbNetDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(
            alias,
            OsErrorDomain.Usb,
            &NativeUsbNet.Open,
            &NativeUsbNet.Close,
            static h => new UsbNetDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out UsbNetDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(
            descriptor,
            OsFamilyKind.UsbNet,
            OsErrorDomain.Usb,
            &NativeUsbNet.OpenDevice,
            &NativeUsbNet.Close,
            static h => new UsbNetDevice(h),
            out device);

    public static UsbNetDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(
            descriptor,
            OsFamilyKind.UsbNet,
            OsErrorDomain.Usb,
            &NativeUsbNet.OpenDevice,
            &NativeUsbNet.Close,
            static h => new UsbNetDevice(h));

    public OsResult TryGetInfo(out UsbNetInfo info)
    {
        info = default;
        OsResult res = TryQueryNative(OsErrorDomain.Usb, &NativeUsbNet.GetInfo, out NativeUsbNetInfo raw);
        if (res.IsOk)
        {
            info = UsbNetInfo.FromNative(in raw);
        }

        return res;
    }

    public UsbNetInfo GetInfo()
    {
        NativeUsbNetInfo raw = QueryNative<NativeUsbNetInfo>(&NativeUsbNet.GetInfo, "UsbNetDevice.GetInfo");
        return UsbNetInfo.FromNative(in raw);
    }

    public OsResult TryGetState(out UsbNetState state)
        => TryQueryNative(OsErrorDomain.Usb, &NativeUsbNet.GetState, out state);

    public UsbNetState GetState()
        => QueryNative<UsbNetState>(&NativeUsbNet.GetState, "UsbNetDevice.GetState");

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeUsbNet.Close(handle, deadline);
}
