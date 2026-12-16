using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

[Flags]
public enum UsbBulkTxFlags : uint
{
    None = 0,
    AutoZlp = 1u << 0
}

[Flags]
public enum UsbBulkEventMask : uint
{
    None = 0,
    RxReady = 1u << 0,
    TxDone = 1u << 1,
    Connected = 1u << 2,
    Disconnected = 1u << 3,
    Error = 1u << 4,
    All = RxReady | TxDone | Connected | Disconnected | Error
}

/// <summary>
/// Static 16-byte USB Vendor Bulk endpoint and buffer configuration snapshot mirroring C <c>os_usb_bulk_info</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct UsbBulkInfo : IEquatable<UsbBulkInfo>
{
    public readonly uint RxBufferBytes;
    public readonly uint TxBufferBytes;
    public readonly ushort MaxPacketSize;
    public readonly byte InterfaceNumber;
    public readonly byte InEndpoint;
    public readonly byte OutEndpoint;

    public bool Equals(UsbBulkInfo other)
        => RxBufferBytes == other.RxBufferBytes
           && TxBufferBytes == other.TxBufferBytes
           && MaxPacketSize == other.MaxPacketSize
           && InterfaceNumber == other.InterfaceNumber
           && InEndpoint == other.InEndpoint
           && OutEndpoint == other.OutEndpoint;

    public override bool Equals(object? obj) => obj is UsbBulkInfo other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(RxBufferBytes, TxBufferBytes, MaxPacketSize, InterfaceNumber, InEndpoint, OutEndpoint);

    public static bool operator ==(UsbBulkInfo left, UsbBulkInfo right) => left.Equals(right);

    public static bool operator !=(UsbBulkInfo left, UsbBulkInfo right) => !left.Equals(right);

    public override string ToString()
        => $"UsbBulkInfo(If={InterfaceNumber}, MPS={MaxPacketSize}, RxBuf={RxBufferBytes}, TxBuf={TxBufferBytes})";
}

/// <summary>
/// Dynamic 32-byte USB Vendor Bulk status snapshot mirroring C <c>os_usb_bulk_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct UsbBulkState : IEquatable<UsbBulkState>
{
    private readonly byte _configured;
    private readonly byte _rxPacketReady;
    public readonly ushort ActiveMaxPacketSize;
    public readonly uint RxPacketLength;
    public readonly ulong RxBytes;
    public readonly ulong TxBytes;
    public readonly uint RxErrorCount;

    public bool Configured => _configured != 0;

    public bool RxPacketReady => _rxPacketReady != 0;

    public bool Equals(UsbBulkState other)
        => _configured == other._configured
           && _rxPacketReady == other._rxPacketReady
           && ActiveMaxPacketSize == other.ActiveMaxPacketSize
           && RxPacketLength == other.RxPacketLength
           && RxBytes == other.RxBytes
           && TxBytes == other.TxBytes
           && RxErrorCount == other.RxErrorCount;

    public override bool Equals(object? obj) => obj is UsbBulkState other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(
            _configured,
            _rxPacketReady,
            ActiveMaxPacketSize,
            RxPacketLength,
            RxBytes,
            TxBytes,
            RxErrorCount);

    public static bool operator ==(UsbBulkState left, UsbBulkState right) => left.Equals(right);

    public static bool operator !=(UsbBulkState left, UsbBulkState right) => !left.Equals(right);

    public override string ToString()
        => $"UsbBulkState(Configured={Configured}, RxReady={RxPacketReady}, RxBytes={RxBytes}, TxBytes={TxBytes})";
}

/// <summary>
/// Typed USB Vendor Bulk packet pipe wrapper for C <c>os_usb_bulk</c>.
/// </summary>
public sealed unsafe class UsbBulkDevice : TypedDeviceBase
{
    private UsbBulkDevice(uint handle)
        : base(handle)
    {
    }

    public static OsResult TryOpen(string path, out UsbBulkDevice? device)
        => DeviceOpenHelper.TryOpenPath(
            path,
            OsErrorDomain.Usb,
            &NativeUsbBulk.OpenPath,
            &NativeUsbBulk.Close,
            static h => new UsbBulkDevice(h),
            out device);

    public static UsbBulkDevice Open(string path)
        => DeviceOpenHelper.OpenPath(
            path,
            OsErrorDomain.Usb,
            &NativeUsbBulk.OpenPath,
            &NativeUsbBulk.Close,
            static h => new UsbBulkDevice(h));

    public static OsResult TryOpenAlias(string alias, out UsbBulkDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(
            alias,
            optional,
            OsErrorDomain.Usb,
            &NativeUsbBulk.Open,
            &NativeUsbBulk.Close,
            static h => new UsbBulkDevice(h),
            out device);

    public static UsbBulkDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(
            alias,
            OsErrorDomain.Usb,
            &NativeUsbBulk.Open,
            &NativeUsbBulk.Close,
            static h => new UsbBulkDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out UsbBulkDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(
            descriptor,
            OsFamilyKind.UsbBulk,
            OsErrorDomain.Usb,
            &NativeUsbBulk.OpenDevice,
            &NativeUsbBulk.Close,
            static h => new UsbBulkDevice(h),
            out device);

    public static UsbBulkDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(
            descriptor,
            OsFamilyKind.UsbBulk,
            OsErrorDomain.Usb,
            &NativeUsbBulk.OpenDevice,
            &NativeUsbBulk.Close,
            static h => new UsbBulkDevice(h));

    public OsResult TrySendPacket(
        ReadOnlySpan<byte> data,
        OsDeadline deadline,
        out int bytesSent,
        UsbBulkTxFlags flags = UsbBulkTxFlags.None)
    {
        bytesSent = 0;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Usb);
        }

        uint outSent = 0;
        fixed (byte* ptr = data)
        {
            OsResult res = NativeUsbBulk.SendPacket(handle, ptr, (uint)data.Length, (uint)flags, deadline, &outSent);
            bytesSent = checked((int)outSent);
            return res;
        }
    }

    public OsResult TrySendPacket(
        ReadOnlySpan<byte> data,
        out int bytesSent,
        UsbBulkTxFlags flags = UsbBulkTxFlags.None)
        => TrySendPacket(data, OsDeadline.Infinite, out bytesSent, flags);

    public int SendPacket(
        ReadOnlySpan<byte> data,
        OsDeadline deadline,
        UsbBulkTxFlags flags = UsbBulkTxFlags.None)
    {
        _ = GetHandleOrThrow();
        TrySendPacket(data, deadline, out int bytesSent, flags).ThrowIfFailed("UsbBulkDevice.SendPacket");
        return bytesSent;
    }

    public int SendPacket(ReadOnlySpan<byte> data, UsbBulkTxFlags flags = UsbBulkTxFlags.None)
        => SendPacket(data, OsDeadline.Infinite, flags);

    public OsResult TryReceivePacket(Span<byte> buffer, OsDeadline deadline, out int bytesReceived)
    {
        bytesReceived = 0;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Usb);
        }

        uint outLen = 0;
        fixed (byte* ptr = buffer)
        {
            OsResult res = NativeUsbBulk.RecvPacket(handle, ptr, (uint)buffer.Length, deadline, &outLen);
            if (res.IsOk)
            {
                bytesReceived = checked((int)outLen);
            }

            return res;
        }
    }

    public OsResult TryReceivePacket(Span<byte> buffer, out int bytesReceived)
        => TryReceivePacket(buffer, OsDeadline.Infinite, out bytesReceived);

    public int ReceivePacket(Span<byte> buffer, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryReceivePacket(buffer, deadline, out int bytesReceived).ThrowIfFailed("UsbBulkDevice.ReceivePacket");
        return bytesReceived;
    }

    public int ReceivePacket(Span<byte> buffer)
        => ReceivePacket(buffer, OsDeadline.Infinite);

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.Usb, &NativeUsbBulk.Abort);

    public void Abort()
        => AbortNative(&NativeUsbBulk.Abort, "UsbBulkDevice.Abort");

    public OsResult TryGetInfo(out UsbBulkInfo info)
        => TryQueryNative(OsErrorDomain.Usb, &NativeUsbBulk.GetInfo, out info);

    public UsbBulkInfo GetInfo()
        => QueryNative<UsbBulkInfo>(&NativeUsbBulk.GetInfo, "UsbBulkDevice.GetInfo");

    public OsResult TryGetState(out UsbBulkState state)
        => TryQueryNative(OsErrorDomain.Usb, &NativeUsbBulk.GetState, out state);

    public UsbBulkState GetState()
        => QueryNative<UsbBulkState>(&NativeUsbBulk.GetState, "UsbBulkDevice.GetState");

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeUsbBulk.Close(handle, deadline);
}
