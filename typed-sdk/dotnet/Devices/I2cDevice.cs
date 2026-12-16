using System.Buffers;
using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

public enum I2cMessageDirection : uint
{
    Write = 0u,
    Read = 1u
}

[Flags]
public enum I2cMessageFlags : uint
{
    None = 0u,
    NoStart = 1u << 0,
    Stop = 1u << 1
}

public enum I2cErrorDetail : uint
{
    None = 0u,
    NackAddr = 1u,
    NackData = 2u,
    ArbitrationLost = 3u,
    BusError = 4u,
    Overrun = 5u,
    BusStuck = 6u,
    ClockStretchTimeout = 7u,
    Dma = 8u
}

/// <summary>
/// Blittable 2-byte I2C slave configuration mirroring C <c>os_i2c_slave_config</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct I2cSlaveConfig : IEquatable<I2cSlaveConfig>
{
    public readonly ushort Address;

    public I2cSlaveConfig(ushort address)
    {
        Address = address;
    }

    public bool Equals(I2cSlaveConfig other) => Address == other.Address;

    public override bool Equals(object? obj) => obj is I2cSlaveConfig other && Equals(other);

    public override int GetHashCode() => Address.GetHashCode();

    public static bool operator ==(I2cSlaveConfig left, I2cSlaveConfig right) => left.Equals(right);

    public static bool operator !=(I2cSlaveConfig left, I2cSlaveConfig right) => !left.Equals(right);

    public override string ToString() => $"I2cSlaveConfig(Addr=0x{Address:X2})";
}

/// <summary>
/// Blittable I2C transfer message mirroring C <c>os_i2c_msg</c> across 32-bit and 64-bit ABIs.
/// Buffers referenced by <see cref="TxBuffer"/> and <see cref="RxBuffer"/> must remain pinned for the
/// duration of <see cref="I2cDevice.Transfer"/>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct I2cMessage : IEquatable<I2cMessage>
{
    public readonly I2cMessageDirection Direction;
    public readonly I2cMessageFlags Flags;
    public readonly nint TxBuffer;
    public readonly nint RxBuffer;
    public readonly uint Length;

    public I2cMessage(
        I2cMessageDirection direction,
        nint txBuffer,
        nint rxBuffer,
        uint length,
        I2cMessageFlags flags = I2cMessageFlags.None)
    {
        Direction = direction;
        Flags = flags;
        TxBuffer = txBuffer;
        RxBuffer = rxBuffer;
        Length = length;
    }

    /// <summary>
    /// Creates a raw I2C write message from a caller-pinned native address.
    /// The caller is responsible for keeping the buffer pinned and alive for the entire duration
    /// of <see cref="I2cDevice.TryTransfer(ReadOnlySpan{I2cMessage}, OsDeadline)"/>.
    /// </summary>
    public static I2cMessage Write(nint txBuffer, uint length, I2cMessageFlags flags = I2cMessageFlags.None)
        => new(I2cMessageDirection.Write, txBuffer, 0, length, flags);

    /// <summary>
    /// Creates a raw I2C write message from a caller-pinned unmanaged pointer.
    /// The caller is responsible for keeping the buffer pinned and alive for the entire duration
    /// of <see cref="I2cDevice.TryTransfer(ReadOnlySpan{I2cMessage}, OsDeadline)"/>.
    /// </summary>
    public static unsafe I2cMessage Write(byte* txBuffer, uint length, I2cMessageFlags flags = I2cMessageFlags.None)
        => new(I2cMessageDirection.Write, (nint)txBuffer, 0, length, flags);

    /// <summary>
    /// Creates a raw I2C read message from a caller-pinned native address.
    /// The caller is responsible for keeping the buffer pinned and alive for the entire duration
    /// of <see cref="I2cDevice.TryTransfer(ReadOnlySpan{I2cMessage}, OsDeadline)"/>.
    /// </summary>
    public static I2cMessage Read(nint rxBuffer, uint length, I2cMessageFlags flags = I2cMessageFlags.None)
        => new(I2cMessageDirection.Read, 0, rxBuffer, length, flags);

    /// <summary>
    /// Creates a raw I2C read message from a caller-pinned unmanaged pointer.
    /// The caller is responsible for keeping the buffer pinned and alive for the entire duration
    /// of <see cref="I2cDevice.TryTransfer(ReadOnlySpan{I2cMessage}, OsDeadline)"/>.
    /// </summary>
    public static unsafe I2cMessage Read(byte* rxBuffer, uint length, I2cMessageFlags flags = I2cMessageFlags.None)
        => new(I2cMessageDirection.Read, 0, (nint)rxBuffer, length, flags);

    public bool Equals(I2cMessage other)
        => Direction == other.Direction
           && Flags == other.Flags
           && TxBuffer == other.TxBuffer
           && RxBuffer == other.RxBuffer
           && Length == other.Length;

    public override bool Equals(object? obj) => obj is I2cMessage other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Direction, Flags, TxBuffer, RxBuffer, Length);

    public static bool operator ==(I2cMessage left, I2cMessage right) => left.Equals(right);

    public static bool operator !=(I2cMessage left, I2cMessage right) => !left.Equals(right);

    public override string ToString()
        => $"I2cMessage(Dir={Direction}, Len={Length}, Flags={Flags})";
}

/// <summary>
/// Safe managed I2C transfer message backed by a <see cref="NativeBuffer"/>.
/// Automatically pinned for the duration of
/// <see cref="I2cDevice.TryTransfer(ReadOnlySpan{I2cBufferMessage}, OsDeadline)"/>.
/// </summary>
public readonly record struct I2cBufferMessage
{
    public NativeBuffer Buffer { get; }
    public I2cMessageDirection Direction { get; }
    public int Length { get; }
    public I2cMessageFlags Flags { get; }

    public I2cBufferMessage(
        NativeBuffer buffer,
        I2cMessageDirection direction,
        int length,
        I2cMessageFlags flags = I2cMessageFlags.None)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (direction is not (I2cMessageDirection.Write or I2cMessageDirection.Read))
        {
            throw new ArgumentOutOfRangeException(nameof(direction), direction, "Invalid I2C message direction.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (length > buffer.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(length), "Length exceeds NativeBuffer size.");
        }

        Buffer = buffer;
        Direction = direction;
        Length = length;
        Flags = flags;
    }

    public static I2cBufferMessage Write(
        NativeBuffer txBuffer,
        int? length = null,
        I2cMessageFlags flags = I2cMessageFlags.None)
    {
        ArgumentNullException.ThrowIfNull(txBuffer);
        return new(txBuffer, I2cMessageDirection.Write, length ?? txBuffer.Length, flags);
    }

    public static I2cBufferMessage Read(
        NativeBuffer rxBuffer,
        int? length = null,
        I2cMessageFlags flags = I2cMessageFlags.None)
    {
        ArgumentNullException.ThrowIfNull(rxBuffer);
        return new(rxBuffer, I2cMessageDirection.Read, length ?? rxBuffer.Length, flags);
    }

    public override string ToString()
        => $"I2cBufferMessage(Dir={Direction}, Len={Length}, Flags={Flags})";
}

/// <summary>
/// Blittable 8-byte static I2C configuration snapshot mirroring C <c>os_i2c_info</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct I2cInfo : IEquatable<I2cInfo>
{
    public readonly uint SpeedHz;
    public readonly ushort Address;
    private readonly byte _autoRecover;

    public bool AutoRecover => _autoRecover != 0;

    public bool Equals(I2cInfo other)
        => SpeedHz == other.SpeedHz
           && Address == other.Address
           && _autoRecover == other._autoRecover;

    public override bool Equals(object? obj) => obj is I2cInfo other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(SpeedHz, Address, _autoRecover);

    public static bool operator ==(I2cInfo left, I2cInfo right) => left.Equals(right);

    public static bool operator !=(I2cInfo left, I2cInfo right) => !left.Equals(right);

    public override string ToString()
        => $"I2cInfo(SpeedHz={SpeedHz}, Addr=0x{Address:X2}, AutoRecover={AutoRecover})";
}

/// <summary>
/// Blittable 32-byte dynamic I2C telemetry snapshot mirroring C <c>os_i2c_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct I2cState : IEquatable<I2cState>
{
    public readonly uint TxCount;
    public readonly uint NackAddrCount;
    public readonly uint NackDataCount;
    public readonly uint ArbitrationLostCount;
    public readonly uint BusErrorCount;
    public readonly uint TimeoutCount;
    public readonly uint RecoverCount;
    private readonly byte _busBusy;

    public bool BusBusy => _busBusy != 0;

    public bool Equals(I2cState other)
        => TxCount == other.TxCount
           && NackAddrCount == other.NackAddrCount
           && NackDataCount == other.NackDataCount
           && ArbitrationLostCount == other.ArbitrationLostCount
           && BusErrorCount == other.BusErrorCount
           && TimeoutCount == other.TimeoutCount
           && RecoverCount == other.RecoverCount
           && _busBusy == other._busBusy;

    public override bool Equals(object? obj) => obj is I2cState other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(
            TxCount,
            NackAddrCount,
            NackDataCount,
            ArbitrationLostCount,
            BusErrorCount,
            TimeoutCount,
            RecoverCount,
            _busBusy);

    public static bool operator ==(I2cState left, I2cState right) => left.Equals(right);

    public static bool operator !=(I2cState left, I2cState right) => !left.Equals(right);

    public override string ToString()
        => $"I2cState(Tx={TxCount}, NackAddr={NackAddrCount}, NackData={NackDataCount}, Busy={BusBusy})";
}

/// <summary>
/// Managed wrapper for a NuttX Typed I2C slave session (<c>os_i2c</c>).
/// </summary>
public sealed unsafe class I2cDevice : TypedDeviceBase
{
    private const int StackMessageLimit = 8;

    private I2cDevice(uint handle)
        : base(handle)
    {
    }

    public static I2cErrorDetail GetErrorDetail(OsResult result)
        => result.Domain == OsErrorDomain.I2c
            ? (I2cErrorDetail)result.Detail
            : I2cErrorDetail.None;

    public static OsResult TryOpen(string path, in I2cSlaveConfig slave, out I2cDevice? device)
        => DeviceOpenHelper.TryOpenPathWithConfig(path, in slave, OsErrorDomain.I2c, &NativeI2c.OpenPath, &NativeI2c.Close, static h => new I2cDevice(h), out device);

    public static I2cDevice Open(string path, in I2cSlaveConfig slave)
        => DeviceOpenHelper.OpenPathWithConfig(path, in slave, OsErrorDomain.I2c, &NativeI2c.OpenPath, &NativeI2c.Close, static h => new I2cDevice(h));

    public static OsResult TryOpenAlias(
        string alias,
        in I2cSlaveConfig slave,
        out I2cDevice? device,
        bool optional = false)
        => DeviceOpenHelper.TryOpenAliasWithConfig(alias, optional, in slave, OsErrorDomain.I2c, &NativeI2c.Open, &NativeI2c.Close, static h => new I2cDevice(h), out device);

    public static I2cDevice OpenAlias(string alias, in I2cSlaveConfig slave)
        => DeviceOpenHelper.OpenAliasWithConfig(alias, in slave, OsErrorDomain.I2c, &NativeI2c.Open, &NativeI2c.Close, static h => new I2cDevice(h));

    public static OsResult TryOpen(
        DeviceDescriptor descriptor,
        in I2cSlaveConfig slave,
        out I2cDevice? device)
        => DeviceOpenHelper.TryOpenDescriptorWithConfig(descriptor, OsFamilyKind.I2c, in slave, OsErrorDomain.I2c, &NativeI2c.OpenDevice, &NativeI2c.Close, static h => new I2cDevice(h), out device);

    public static I2cDevice Open(DeviceDescriptor descriptor, in I2cSlaveConfig slave)
        => DeviceOpenHelper.OpenDescriptorWithConfig(descriptor, OsFamilyKind.I2c, in slave, OsErrorDomain.I2c, &NativeI2c.OpenDevice, &NativeI2c.Close, static h => new I2cDevice(h));

    public OsResult TryProbe(OsDeadline deadline)
        => TryInvokeWithDeadline(OsErrorDomain.I2c, &NativeI2c.Probe, deadline);

    public OsResult TryProbe()
        => TryProbe(OsDeadline.Infinite);

    public void Probe(OsDeadline deadline)
        => InvokeWithDeadline(&NativeI2c.Probe, deadline, "I2cDevice.Probe");

    public void Probe()
        => Probe(OsDeadline.Infinite);

    public OsResult TryWrite(ReadOnlySpan<byte> tx, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.I2c);
        }

        fixed (byte* txPtr = tx)
        {
            return NativeI2c.Write(handle, txPtr, (uint)tx.Length, deadline);
        }
    }

    public OsResult TryWrite(ReadOnlySpan<byte> tx)
        => TryWrite(tx, OsDeadline.Infinite);

    public void Write(ReadOnlySpan<byte> tx, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryWrite(tx, deadline).ThrowIfFailed("I2cDevice.Write");
    }

    public void Write(ReadOnlySpan<byte> tx)
        => Write(tx, OsDeadline.Infinite);

    public OsResult TryRead(Span<byte> rx, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.I2c);
        }

        fixed (byte* rxPtr = rx)
        {
            return NativeI2c.Read(handle, rxPtr, (uint)rx.Length, deadline);
        }
    }

    public OsResult TryRead(Span<byte> rx)
        => TryRead(rx, OsDeadline.Infinite);

    public void Read(Span<byte> rx, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryRead(rx, deadline).ThrowIfFailed("I2cDevice.Read");
    }

    public void Read(Span<byte> rx)
        => Read(rx, OsDeadline.Infinite);

    public OsResult TryWriteRead(ReadOnlySpan<byte> tx, Span<byte> rx, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.I2c);
        }

        fixed (byte* txPtr = tx)
        fixed (byte* rxPtr = rx)
        {
            return NativeI2c.WriteRead(handle, txPtr, (uint)tx.Length, rxPtr, (uint)rx.Length, deadline);
        }
    }

    public OsResult TryWriteRead(ReadOnlySpan<byte> tx, Span<byte> rx)
        => TryWriteRead(tx, rx, OsDeadline.Infinite);

    public void WriteRead(ReadOnlySpan<byte> tx, Span<byte> rx, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryWriteRead(tx, rx, deadline).ThrowIfFailed("I2cDevice.WriteRead");
    }

    public void WriteRead(ReadOnlySpan<byte> tx, Span<byte> rx)
        => WriteRead(tx, rx, OsDeadline.Infinite);

    public OsResult TryTransfer(ReadOnlySpan<I2cMessage> messages, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.I2c);
        }

        fixed (I2cMessage* msgsPtr = messages)
        {
            return NativeI2c.Transfer(handle, msgsPtr, (uint)messages.Length, deadline);
        }
    }

    public OsResult TryTransfer(ReadOnlySpan<I2cMessage> messages)
        => TryTransfer(messages, OsDeadline.Infinite);

    public void Transfer(ReadOnlySpan<I2cMessage> messages, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryTransfer(messages, deadline).ThrowIfFailed("I2cDevice.Transfer");
    }

    public void Transfer(ReadOnlySpan<I2cMessage> messages)
        => Transfer(messages, OsDeadline.Infinite);

    public OsResult TryTransfer(ReadOnlySpan<I2cBufferMessage> messages, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.I2c);
        }

        if (messages.IsEmpty)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.I2c);
        }

        for (int i = 0; i < messages.Length; i++)
        {
            ref readonly I2cBufferMessage msg = ref messages[i];
            if (msg.Buffer is null
                || msg.Length < 0
                || msg.Length > msg.Buffer.Length
                || msg.Direction is not (I2cMessageDirection.Write or I2cMessageDirection.Read))
            {
                return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.I2c);
            }
        }

        if (messages.Length <= StackMessageLimit)
        {
            I2cMessage* stackMsgs = stackalloc I2cMessage[messages.Length];
            return TryTransferCore(handle, messages, stackMsgs, deadline);
        }

        I2cMessage[] rented = ArrayPool<I2cMessage>.Shared.Rent(messages.Length);
        try
        {
            fixed (I2cMessage* nativeMsgs = rented)
            {
                return TryTransferCore(handle, messages, nativeMsgs, deadline);
            }
        }
        finally
        {
            ArrayPool<I2cMessage>.Shared.Return(rented);
        }
    }

    public OsResult TryTransfer(ReadOnlySpan<I2cBufferMessage> messages)
        => TryTransfer(messages, OsDeadline.Infinite);

    public void Transfer(ReadOnlySpan<I2cBufferMessage> messages, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryTransfer(messages, deadline).ThrowIfFailed("I2cDevice.Transfer");
    }

    public void Transfer(ReadOnlySpan<I2cBufferMessage> messages)
        => Transfer(messages, OsDeadline.Infinite);

    private static OsResult TryTransferCore(
        uint handle,
        ReadOnlySpan<I2cBufferMessage> messages,
        I2cMessage* nativeMsgs,
        OsDeadline deadline)
    {
        int pinnedCount = 0;
        try
        {
            for (int i = 0; i < messages.Length; i++)
            {
                ref readonly I2cBufferMessage msg = ref messages[i];
                if (!msg.Buffer.TryPin(out nint addr))
                {
                    return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.I2c);
                }

                pinnedCount = i + 1;
                nativeMsgs[i] = msg.Direction == I2cMessageDirection.Write
                    ? I2cMessage.Write(addr, (uint)msg.Length, msg.Flags)
                    : I2cMessage.Read(addr, (uint)msg.Length, msg.Flags);
            }

            return NativeI2c.Transfer(handle, nativeMsgs, (uint)messages.Length, deadline);
        }
        finally
        {
            for (int i = pinnedCount - 1; i >= 0; i--)
            {
                messages[i].Buffer.Unpin();
            }
        }
    }

    public OsResult TryRecoverBus(OsDeadline deadline)
        => TryInvokeWithDeadline(OsErrorDomain.I2c, &NativeI2c.RecoverBus, deadline);

    public OsResult TryRecoverBus()
        => TryRecoverBus(OsDeadline.Infinite);

    public void RecoverBus(OsDeadline deadline)
        => InvokeWithDeadline(&NativeI2c.RecoverBus, deadline, "I2cDevice.RecoverBus");

    public void RecoverBus()
        => RecoverBus(OsDeadline.Infinite);

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.I2c, &NativeI2c.Abort);

    public void Abort()
        => AbortNative(&NativeI2c.Abort, "I2cDevice.Abort");

    public OsResult TryGetInfo(out I2cInfo info)
        => TryQueryNative(OsErrorDomain.I2c, &NativeI2c.GetInfo, out info);

    public I2cInfo GetInfo()
        => QueryNative<I2cInfo>(&NativeI2c.GetInfo, "I2cDevice.GetInfo");

    public OsResult TryGetState(out I2cState state)
        => TryQueryNative(OsErrorDomain.I2c, &NativeI2c.GetState, out state);

    public I2cState GetState()
        => QueryNative<I2cState>(&NativeI2c.GetState, "I2cDevice.GetState");

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeI2c.Close(handle, deadline);
}
