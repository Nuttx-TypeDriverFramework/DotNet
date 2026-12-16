using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

public enum UartParity : uint
{
    None = 0u,
    Even = 1u,
    Odd = 2u
}

[Flags]
public enum UartRxFlags : uint
{
    None = 0u,
    Error = 1u << 0,
    Dropped = 1u << 1,
    IdleEnd = 1u << 2,
    Packet = 1u << 3
}

[Flags]
public enum UartEventMask : uint
{
    None = 0u,
    RxReady = 1u << 0,
    TxDone = 1u << 1,
    Error = 1u << 2,
    All = RxReady | TxDone | Error
}

/// <summary>
/// Blittable 16-byte UART line parameters mirroring C <c>os_uart_line</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct UartLineConfig : IEquatable<UartLineConfig>
{
    public readonly uint BaudRate;
    public readonly byte DataBits;
    public readonly UartParity Parity;
    public readonly byte StopHalfBits;

    public UartLineConfig(
        uint baudRate,
        byte dataBits = 8,
        UartParity parity = UartParity.None,
        byte stopHalfBits = 2)
    {
        BaudRate = baudRate;
        DataBits = dataBits;
        Parity = parity;
        StopHalfBits = stopHalfBits;
    }

    public bool Equals(UartLineConfig other)
        => BaudRate == other.BaudRate
           && DataBits == other.DataBits
           && Parity == other.Parity
           && StopHalfBits == other.StopHalfBits;

    public override bool Equals(object? obj) => obj is UartLineConfig other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(BaudRate, DataBits, Parity, StopHalfBits);

    public static bool operator ==(UartLineConfig left, UartLineConfig right) => left.Equals(right);

    public static bool operator !=(UartLineConfig left, UartLineConfig right) => !left.Equals(right);

    public override string ToString()
        => $"UartLineConfig({BaudRate}bps, {DataBits}b, {Parity}, stop={StopHalfBits / 2.0:0.#})";
}

/// <summary>
/// Blittable 12-byte read metadata mirroring C <c>os_uart_rx_info</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct UartRxInfo : IEquatable<UartRxInfo>
{
    public readonly uint BytesRead;
    public readonly UartRxFlags Flags;
    public readonly uint DroppedBytes;

    public bool Equals(UartRxInfo other)
        => BytesRead == other.BytesRead
           && Flags == other.Flags
           && DroppedBytes == other.DroppedBytes;

    public override bool Equals(object? obj) => obj is UartRxInfo other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(BytesRead, Flags, DroppedBytes);

    public static bool operator ==(UartRxInfo left, UartRxInfo right) => left.Equals(right);

    public static bool operator !=(UartRxInfo left, UartRxInfo right) => !left.Equals(right);

    public override string ToString()
        => $"UartRxInfo(BytesRead={BytesRead}, Flags={Flags}, Dropped={DroppedBytes})";
}

/// <summary>
/// Blittable 28-byte static UART configuration snapshot mirroring C <c>os_uart_info</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct UartInfo : IEquatable<UartInfo>
{
    public readonly UartLineConfig InitialLine;
    public readonly uint RxRingBytes;
    public readonly uint MaxPacketBytes;
    private readonly byte _rxEnabled;

    public bool RxEnabled => _rxEnabled != 0;

    public bool Equals(UartInfo other)
        => InitialLine == other.InitialLine
           && RxRingBytes == other.RxRingBytes
           && MaxPacketBytes == other.MaxPacketBytes
           && _rxEnabled == other._rxEnabled;

    public override bool Equals(object? obj) => obj is UartInfo other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(InitialLine, RxRingBytes, MaxPacketBytes, _rxEnabled);

    public static bool operator ==(UartInfo left, UartInfo right) => left.Equals(right);

    public static bool operator !=(UartInfo left, UartInfo right) => !left.Equals(right);

    public override string ToString()
        => $"UartInfo(Line={InitialLine}, RxRing={RxRingBytes}, MaxPkt={MaxPacketBytes}, RxEnabled={RxEnabled})";
}

/// <summary>
/// Exact 48-byte dynamic UART telemetry snapshot mirroring C <c>os_uart_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct UartState : IEquatable<UartState>
{
    public readonly UartLineConfig ActualLine;
    public readonly ulong RxBytes;
    public readonly ulong TxBytes;
    public readonly uint ErrorCount;
    public readonly uint DroppedBytes;
    public readonly uint RxUnreadBytes;

    public bool Equals(UartState other)
        => ActualLine == other.ActualLine
           && RxBytes == other.RxBytes
           && TxBytes == other.TxBytes
           && ErrorCount == other.ErrorCount
           && DroppedBytes == other.DroppedBytes
           && RxUnreadBytes == other.RxUnreadBytes;

    public override bool Equals(object? obj) => obj is UartState other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(ActualLine, RxBytes, TxBytes, ErrorCount, DroppedBytes, RxUnreadBytes);

    public static bool operator ==(UartState left, UartState right) => left.Equals(right);

    public static bool operator !=(UartState left, UartState right) => !left.Equals(right);

    public override string ToString()
        => $"UartState(Line={ActualLine}, Rx={RxBytes}, Tx={TxBytes}, Unread={RxUnreadBytes}, Errors={ErrorCount})";
}

/// <summary>
/// Managed wrapper for a NuttX Typed UART session (<c>os_uart</c>).
/// Subscribe to RX/TX/error events via <see cref="OsWaitset.Bind(UartDevice, UartEventMask, ulong, WaitsetFlags)"/>.
/// </summary>
public sealed unsafe class UartDevice : TypedDeviceBase
{
    private UartDevice(uint handle)
        : base(handle)
    {
    }

    public static OsResult TryOpen(string path, out UartDevice? device)
        => DeviceOpenHelper.TryOpenPath(path, OsErrorDomain.Uart, &NativeUart.OpenPath, &NativeUart.Close, static h => new UartDevice(h), out device);

    public static UartDevice Open(string path)
        => DeviceOpenHelper.OpenPath(path, OsErrorDomain.Uart, &NativeUart.OpenPath, &NativeUart.Close, static h => new UartDevice(h));

    public static OsResult TryOpenAlias(string alias, out UartDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(alias, optional, OsErrorDomain.Uart, &NativeUart.Open, &NativeUart.Close, static h => new UartDevice(h), out device);

    public static UartDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(alias, OsErrorDomain.Uart, &NativeUart.Open, &NativeUart.Close, static h => new UartDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out UartDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(descriptor, OsFamilyKind.Uart, OsErrorDomain.Uart, &NativeUart.OpenDevice, &NativeUart.Close, static h => new UartDevice(h), out device);

    public static UartDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(descriptor, OsFamilyKind.Uart, OsErrorDomain.Uart, &NativeUart.OpenDevice, &NativeUart.Close, static h => new UartDevice(h));

    public OsResult TryConfigure(in UartLineConfig line)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Uart);
        }

        UartLineConfig copy = line;
        return NativeUart.Configure(handle, &copy);
    }

    public void Configure(in UartLineConfig line)
    {
        _ = GetHandleOrThrow();
        TryConfigure(in line).ThrowIfFailed("UartDevice.Configure");
    }

    public OsResult TrySend(ReadOnlySpan<byte> data, OsDeadline deadline, out int bytesSent)
    {
        bytesSent = 0;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Uart);
        }

        uint sent = 0u;
        fixed (byte* ptr = data)
        {
            OsResult res = NativeUart.Send(handle, ptr, (uint)data.Length, deadline, &sent);
            bytesSent = checked((int)sent);
            return res;
        }
    }

    public OsResult TrySend(ReadOnlySpan<byte> data, out int bytesSent)
        => TrySend(data, OsDeadline.Infinite, out bytesSent);

    public int Send(ReadOnlySpan<byte> data, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TrySend(data, deadline, out int bytesSent).ThrowIfFailed("UartDevice.Send");
        return bytesSent;
    }

    public int Send(ReadOnlySpan<byte> data)
        => Send(data, OsDeadline.Infinite);

    public OsResult TryDrain(OsDeadline deadline)
        => TryInvokeWithDeadline(OsErrorDomain.Uart, &NativeUart.Drain, deadline);

    public OsResult TryDrain()
        => TryDrain(OsDeadline.Infinite);

    public void Drain(OsDeadline deadline)
        => InvokeWithDeadline(&NativeUart.Drain, deadline, "UartDevice.Drain");

    public void Drain()
        => Drain(OsDeadline.Infinite);

    public OsResult TryRead(Span<byte> buffer, OsDeadline deadline, out UartRxInfo info)
    {
        info = default;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Uart);
        }

        UartRxInfo raw = default;
        fixed (byte* ptr = buffer)
        {
            OsResult res = NativeUart.Read(handle, ptr, (uint)buffer.Length, deadline, &raw);
            info = raw;
            return res;
        }
    }

    public OsResult TryRead(Span<byte> buffer, out UartRxInfo info)
        => TryRead(buffer, OsDeadline.Infinite, out info);

    public UartRxInfo Read(Span<byte> buffer, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryRead(buffer, deadline, out UartRxInfo info).ThrowIfFailed("UartDevice.Read");
        return info;
    }

    public UartRxInfo Read(Span<byte> buffer)
        => Read(buffer, OsDeadline.Infinite);

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.Uart, &NativeUart.Abort);

    public void Abort()
        => AbortNative(&NativeUart.Abort, "UartDevice.Abort");

    public OsResult TryGetInfo(out UartInfo info)
        => TryQueryNative(OsErrorDomain.Uart, &NativeUart.GetInfo, out info);

    public UartInfo GetInfo()
        => QueryNative<UartInfo>(&NativeUart.GetInfo, "UartDevice.GetInfo");

    public OsResult TryGetState(out UartState state)
        => TryQueryNative(OsErrorDomain.Uart, &NativeUart.GetState, out state);

    public UartState GetState()
        => QueryNative<UartState>(&NativeUart.GetState, "UartDevice.GetState");

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeUart.Close(handle, deadline);
}
