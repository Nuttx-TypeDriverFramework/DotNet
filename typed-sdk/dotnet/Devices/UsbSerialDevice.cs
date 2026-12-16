using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

public enum UsbSerialParity : uint
{
    None = 0,
    Odd = 1,
    Even = 2,
    Mark = 3,
    Space = 4
}

[Flags]
public enum UsbSerialEventMask : uint
{
    None = 0,
    RxReady = 1u << 0,
    TxDone = 1u << 1,
    LineState = 1u << 2,
    LineCoding = 1u << 3,
    Connected = 1u << 4,
    Disconnected = 1u << 5,
    Error = 1u << 6,
    All = RxReady | TxDone | LineState | LineCoding | Connected | Disconnected | Error
}

/// <summary>
/// Blittable 16-byte CDC-ACM line coding descriptor mirroring C <c>os_usb_serial_line_coding</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct UsbSerialLineCoding : IEquatable<UsbSerialLineCoding>
{
    public readonly uint BaudRate;
    public readonly byte StopBits;
    public readonly UsbSerialParity Parity;
    public readonly byte DataBits;

    public bool Equals(UsbSerialLineCoding other)
        => BaudRate == other.BaudRate
           && StopBits == other.StopBits
           && Parity == other.Parity
           && DataBits == other.DataBits;

    public override bool Equals(object? obj) => obj is UsbSerialLineCoding other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(BaudRate, StopBits, Parity, DataBits);

    public static bool operator ==(UsbSerialLineCoding left, UsbSerialLineCoding right) => left.Equals(right);

    public static bool operator !=(UsbSerialLineCoding left, UsbSerialLineCoding right) => !left.Equals(right);

    public override string ToString()
        => $"UsbSerialLineCoding({BaudRate}, {DataBits}-{Parity}-{StopBits})";
}

/// <summary>
/// Static 16-byte CDC-ACM endpoint and buffer configuration snapshot mirroring C <c>os_usb_serial_info</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct UsbSerialInfo : IEquatable<UsbSerialInfo>
{
    public readonly uint RxRingBytes;
    public readonly uint TxBufferBytes;
    public readonly ushort MaxPacketSize;
    public readonly byte InterfaceNumber;
    public readonly byte InEndpoint;
    public readonly byte OutEndpoint;
    public readonly byte InterruptEndpoint;
    private readonly byte _requireDtr;

    public bool RequireDtr => _requireDtr != 0;

    public bool Equals(UsbSerialInfo other)
        => RxRingBytes == other.RxRingBytes
           && TxBufferBytes == other.TxBufferBytes
           && MaxPacketSize == other.MaxPacketSize
           && InterfaceNumber == other.InterfaceNumber
           && InEndpoint == other.InEndpoint
           && OutEndpoint == other.OutEndpoint
           && InterruptEndpoint == other.InterruptEndpoint
           && _requireDtr == other._requireDtr;

    public override bool Equals(object? obj) => obj is UsbSerialInfo other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(
            RxRingBytes,
            TxBufferBytes,
            MaxPacketSize,
            InterfaceNumber,
            InEndpoint,
            OutEndpoint,
            InterruptEndpoint,
            _requireDtr);

    public static bool operator ==(UsbSerialInfo left, UsbSerialInfo right) => left.Equals(right);

    public static bool operator !=(UsbSerialInfo left, UsbSerialInfo right) => !left.Equals(right);

    public override string ToString()
        => $"UsbSerialInfo(If={InterfaceNumber}, MPS={MaxPacketSize}, RxRing={RxRingBytes}, TxBuf={TxBufferBytes})";
}

/// <summary>
/// Dynamic 48-byte CDC-ACM runtime status snapshot mirroring C <c>os_usb_serial_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct UsbSerialState : IEquatable<UsbSerialState>
{
    private readonly byte _configured;
    private readonly byte _dtr;
    private readonly byte _rts;
    public readonly UsbSerialLineCoding LineCoding;
    public readonly uint RxBuffered;
    public readonly uint RxBackpressureCount;
    public readonly uint RxErrorCount;
    public readonly ulong RxBytes;
    public readonly ulong TxBytes;

    public bool Configured => _configured != 0;

    public bool Dtr => _dtr != 0;

    public bool Rts => _rts != 0;

    public bool Equals(UsbSerialState other)
        => _configured == other._configured
           && _dtr == other._dtr
           && _rts == other._rts
           && LineCoding.Equals(other.LineCoding)
           && RxBuffered == other.RxBuffered
           && RxBackpressureCount == other.RxBackpressureCount
           && RxErrorCount == other.RxErrorCount
           && RxBytes == other.RxBytes
           && TxBytes == other.TxBytes;

    public override bool Equals(object? obj) => obj is UsbSerialState other && Equals(other);

    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(_configured);
        hash.Add(_dtr);
        hash.Add(_rts);
        hash.Add(LineCoding);
        hash.Add(RxBuffered);
        hash.Add(RxBackpressureCount);
        hash.Add(RxErrorCount);
        hash.Add(RxBytes);
        hash.Add(TxBytes);
        return hash.ToHashCode();
    }

    public static bool operator ==(UsbSerialState left, UsbSerialState right) => left.Equals(right);

    public static bool operator !=(UsbSerialState left, UsbSerialState right) => !left.Equals(right);

    public override string ToString()
        => $"UsbSerialState(Configured={Configured}, DTR={Dtr}, RTS={Rts}, RxBytes={RxBytes}, TxBytes={TxBytes})";
}

/// <summary>
/// Typed USB CDC-ACM virtual serial device wrapper for C <c>os_usb_serial</c>.
/// </summary>
public sealed unsafe class UsbSerialDevice : TypedDeviceBase
{
    private UsbSerialDevice(uint handle)
        : base(handle)
    {
    }

    public static OsResult TryOpen(string path, out UsbSerialDevice? device)
        => DeviceOpenHelper.TryOpenPath(
            path,
            OsErrorDomain.Usb,
            &NativeUsbSerial.OpenPath,
            &NativeUsbSerial.Close,
            static h => new UsbSerialDevice(h),
            out device);

    public static UsbSerialDevice Open(string path)
        => DeviceOpenHelper.OpenPath(
            path,
            OsErrorDomain.Usb,
            &NativeUsbSerial.OpenPath,
            &NativeUsbSerial.Close,
            static h => new UsbSerialDevice(h));

    public static OsResult TryOpenAlias(string alias, out UsbSerialDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(
            alias,
            optional,
            OsErrorDomain.Usb,
            &NativeUsbSerial.Open,
            &NativeUsbSerial.Close,
            static h => new UsbSerialDevice(h),
            out device);

    public static UsbSerialDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(
            alias,
            OsErrorDomain.Usb,
            &NativeUsbSerial.Open,
            &NativeUsbSerial.Close,
            static h => new UsbSerialDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out UsbSerialDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(
            descriptor,
            OsFamilyKind.UsbSerial,
            OsErrorDomain.Usb,
            &NativeUsbSerial.OpenDevice,
            &NativeUsbSerial.Close,
            static h => new UsbSerialDevice(h),
            out device);

    public static UsbSerialDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(
            descriptor,
            OsFamilyKind.UsbSerial,
            OsErrorDomain.Usb,
            &NativeUsbSerial.OpenDevice,
            &NativeUsbSerial.Close,
            static h => new UsbSerialDevice(h));

    public OsResult TryRead(Span<byte> buffer, OsDeadline deadline, out int bytesRead)
    {
        bytesRead = 0;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Usb);
        }

        uint outRead = 0;
        fixed (byte* ptr = buffer)
        {
            OsResult res = NativeUsbSerial.Read(handle, ptr, (uint)buffer.Length, deadline, &outRead);
            if (res.IsOk)
            {
                bytesRead = checked((int)outRead);
            }

            return res;
        }
    }

    public OsResult TryRead(Span<byte> buffer, out int bytesRead)
        => TryRead(buffer, OsDeadline.Infinite, out bytesRead);

    public int Read(Span<byte> buffer, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryRead(buffer, deadline, out int bytesRead).ThrowIfFailed("UsbSerialDevice.Read");
        return bytesRead;
    }

    public int Read(Span<byte> buffer)
        => Read(buffer, OsDeadline.Infinite);

    public OsResult TryWrite(ReadOnlySpan<byte> data, OsDeadline deadline, out int bytesWritten)
    {
        bytesWritten = 0;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Usb);
        }

        uint outWritten = 0;
        fixed (byte* ptr = data)
        {
            OsResult res = NativeUsbSerial.Write(handle, ptr, (uint)data.Length, deadline, &outWritten);
            bytesWritten = checked((int)outWritten);
            return res;
        }
    }

    public OsResult TryWrite(ReadOnlySpan<byte> data, out int bytesWritten)
        => TryWrite(data, OsDeadline.Infinite, out bytesWritten);

    public int Write(ReadOnlySpan<byte> data, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryWrite(data, deadline, out int bytesWritten).ThrowIfFailed("UsbSerialDevice.Write");
        return bytesWritten;
    }

    public int Write(ReadOnlySpan<byte> data)
        => Write(data, OsDeadline.Infinite);

    public OsResult TryDrain(OsDeadline deadline)
        => TryInvokeWithDeadline(OsErrorDomain.Usb, &NativeUsbSerial.Drain, deadline);

    public OsResult TryDrain()
        => TryDrain(OsDeadline.Infinite);

    public void Drain(OsDeadline deadline)
        => InvokeWithDeadline(&NativeUsbSerial.Drain, deadline, "UsbSerialDevice.Drain");

    public void Drain()
        => Drain(OsDeadline.Infinite);

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.Usb, &NativeUsbSerial.Abort);

    public void Abort()
        => AbortNative(&NativeUsbSerial.Abort, "UsbSerialDevice.Abort");

    public OsResult TryGetInfo(out UsbSerialInfo info)
        => TryQueryNative(OsErrorDomain.Usb, &NativeUsbSerial.GetInfo, out info);

    public UsbSerialInfo GetInfo()
        => QueryNative<UsbSerialInfo>(&NativeUsbSerial.GetInfo, "UsbSerialDevice.GetInfo");

    public OsResult TryGetState(out UsbSerialState state)
        => TryQueryNative(OsErrorDomain.Usb, &NativeUsbSerial.GetState, out state);

    public UsbSerialState GetState()
        => QueryNative<UsbSerialState>(&NativeUsbSerial.GetState, "UsbSerialDevice.GetState");

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeUsbSerial.Close(handle, deadline);
}
