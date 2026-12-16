using System.Buffers;
using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

public enum SpiMode : uint
{
    Mode0 = 0u,
    Mode1 = 1u,
    Mode2 = 2u,
    Mode3 = 3u
}

/// <summary>
/// Blittable 16-byte SPI slave configuration mirroring C <c>os_spi_slave_config</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct SpiSlaveConfig : IEquatable<SpiSlaveConfig>
{
    public const uint CsNone = uint.MaxValue;

    public readonly uint CsId;
    public readonly uint MaxHz;
    public readonly SpiMode Mode;
    public readonly byte BitsPerWord;
    private readonly byte _lsbFirst;

    public SpiSlaveConfig(
        uint csId,
        uint maxHz,
        SpiMode mode = SpiMode.Mode0,
        byte bitsPerWord = 8,
        bool lsbFirst = false)
    {
        CsId = csId;
        MaxHz = maxHz;
        Mode = mode;
        BitsPerWord = bitsPerWord;
        _lsbFirst = lsbFirst ? (byte)1 : (byte)0;
    }

    public bool LsbFirst => _lsbFirst != 0;

    public bool Equals(SpiSlaveConfig other)
        => CsId == other.CsId
           && MaxHz == other.MaxHz
           && Mode == other.Mode
           && BitsPerWord == other.BitsPerWord
           && _lsbFirst == other._lsbFirst;

    public override bool Equals(object? obj) => obj is SpiSlaveConfig other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(CsId, MaxHz, Mode, BitsPerWord, _lsbFirst);

    public static bool operator ==(SpiSlaveConfig left, SpiSlaveConfig right) => left.Equals(right);

    public static bool operator !=(SpiSlaveConfig left, SpiSlaveConfig right) => !left.Equals(right);

    public override string ToString()
        => $"SpiSlaveConfig(Cs={CsId}, MaxHz={MaxHz}, Mode={Mode}, Bits={BitsPerWord}, LsbFirst={LsbFirst})";
}

/// <summary>
/// Blittable transfer segment mirroring C <c>os_spi_transfer_desc</c> across 32-bit and 64-bit ABIs.
/// Buffers referenced by <see cref="TxBuffer"/> and <see cref="RxBuffer"/> must remain pinned for the
/// duration of <see cref="SpiDevice.TransferSequence"/>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct SpiTransferSegment : IEquatable<SpiTransferSegment>
{
    public readonly nint TxBuffer;
    public readonly nint RxBuffer;
    public readonly uint Length;
    private readonly byte _keepCsActive;

    public SpiTransferSegment(nint txBuffer, nint rxBuffer, uint length, bool keepCsActive = false)
    {
        TxBuffer = txBuffer;
        RxBuffer = rxBuffer;
        Length = length;
        _keepCsActive = keepCsActive ? (byte)1 : (byte)0;
    }

    /// <summary>
    /// Creates a raw transfer segment from caller-pinned native addresses.
    /// The caller is responsible for keeping both buffers pinned and alive for the entire duration
    /// of <see cref="SpiDevice.TryTransferSequence(ReadOnlySpan{SpiTransferSegment}, OsDeadline)"/>.
    /// </summary>
    public static SpiTransferSegment FromPointers(
        nint txBuffer,
        nint rxBuffer,
        int length,
        bool keepCsActive = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        return new SpiTransferSegment(txBuffer, rxBuffer, (uint)length, keepCsActive);
    }

    /// <summary>
    /// Creates a raw transfer segment from caller-pinned unmanaged pointers.
    /// The caller is responsible for keeping both buffers pinned and alive for the entire duration
    /// of <see cref="SpiDevice.TryTransferSequence(ReadOnlySpan{SpiTransferSegment}, OsDeadline)"/>.
    /// </summary>
    public static unsafe SpiTransferSegment FromPointers(
        byte* txBuffer,
        byte* rxBuffer,
        uint length,
        bool keepCsActive = false)
        => new((nint)txBuffer, (nint)rxBuffer, length, keepCsActive);

    public bool KeepCsActive => _keepCsActive != 0;

    public bool Equals(SpiTransferSegment other)
        => TxBuffer == other.TxBuffer
           && RxBuffer == other.RxBuffer
           && Length == other.Length
           && _keepCsActive == other._keepCsActive;

    public override bool Equals(object? obj) => obj is SpiTransferSegment other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(TxBuffer, RxBuffer, Length, _keepCsActive);

    public static bool operator ==(SpiTransferSegment left, SpiTransferSegment right) => left.Equals(right);

    public static bool operator !=(SpiTransferSegment left, SpiTransferSegment right) => !left.Equals(right);

    public override string ToString()
        => $"SpiTransferSegment(Len={Length}, KeepCs={KeepCsActive})";
}

/// <summary>
/// Safe managed SPI transfer segment backed by <see cref="NativeBuffer"/> instances.
/// Automatically pinned for the duration of
/// <see cref="SpiDevice.TryTransferSequence(ReadOnlySpan{SpiBufferSegment}, OsDeadline)"/>.
/// </summary>
public readonly record struct SpiBufferSegment
{
    public NativeBuffer? TxBuffer { get; }
    public NativeBuffer? RxBuffer { get; }
    public int Length { get; }
    public bool KeepCsActive { get; }

    public SpiBufferSegment(
        NativeBuffer? txBuffer,
        NativeBuffer? rxBuffer,
        int length,
        bool keepCsActive = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (txBuffer is null && rxBuffer is null)
        {
            throw new ArgumentException("At least one of TxBuffer or RxBuffer must be non-null.");
        }

        if (txBuffer is not null && length > txBuffer.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(length), "Length exceeds TX NativeBuffer size.");
        }

        if (rxBuffer is not null && length > rxBuffer.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(length), "Length exceeds RX NativeBuffer size.");
        }

        TxBuffer = txBuffer;
        RxBuffer = rxBuffer;
        Length = length;
        KeepCsActive = keepCsActive;
    }

    public static SpiBufferSegment FromBuffers(
        NativeBuffer? txBuffer,
        NativeBuffer? rxBuffer,
        int length,
        bool keepCsActive = false)
        => new(txBuffer, rxBuffer, length, keepCsActive);

    public static SpiBufferSegment TxOnly(NativeBuffer txBuffer, int? length = null, bool keepCsActive = false)
    {
        ArgumentNullException.ThrowIfNull(txBuffer);
        return new(txBuffer, null, length ?? txBuffer.Length, keepCsActive);
    }

    public static SpiBufferSegment RxOnly(NativeBuffer rxBuffer, int? length = null, bool keepCsActive = false)
    {
        ArgumentNullException.ThrowIfNull(rxBuffer);
        return new(null, rxBuffer, length ?? rxBuffer.Length, keepCsActive);
    }

    public override string ToString()
        => $"SpiBufferSegment(HasTx={TxBuffer is not null}, HasRx={RxBuffer is not null}, Len={Length}, KeepCs={KeepCsActive})";
}

/// <summary>
/// Blittable 20-byte static SPI session snapshot mirroring C <c>os_spi_info</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct SpiInfo : IEquatable<SpiInfo>
{
    public readonly uint BusMaxHz;
    public readonly uint MaxHz;
    public readonly uint CsId;
    public readonly SpiMode Mode;
    public readonly byte BitsPerWord;
    private readonly byte _lsbFirst;

    public bool LsbFirst => _lsbFirst != 0;

    public bool Equals(SpiInfo other)
        => BusMaxHz == other.BusMaxHz
           && MaxHz == other.MaxHz
           && CsId == other.CsId
           && Mode == other.Mode
           && BitsPerWord == other.BitsPerWord
           && _lsbFirst == other._lsbFirst;

    public override bool Equals(object? obj) => obj is SpiInfo other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(BusMaxHz, MaxHz, CsId, Mode, BitsPerWord, _lsbFirst);

    public static bool operator ==(SpiInfo left, SpiInfo right) => left.Equals(right);

    public static bool operator !=(SpiInfo left, SpiInfo right) => !left.Equals(right);

    public override string ToString()
        => $"SpiInfo(BusMaxHz={BusMaxHz}, MaxHz={MaxHz}, Cs={CsId}, Mode={Mode}, Bits={BitsPerWord})";
}

/// <summary>
/// Blittable 40-byte dynamic SPI telemetry snapshot mirroring C <c>os_spi_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct SpiState : IEquatable<SpiState>
{
    public readonly ulong TxBytes;
    public readonly ulong RxBytes;
    public readonly uint Transfers;
    public readonly uint ErrorCount;
    public readonly uint ActualHz;
    public readonly uint ActiveSessions;
    private readonly byte _busy;

    public bool Busy => _busy != 0;

    public bool Equals(SpiState other)
        => TxBytes == other.TxBytes
           && RxBytes == other.RxBytes
           && Transfers == other.Transfers
           && ErrorCount == other.ErrorCount
           && ActualHz == other.ActualHz
           && ActiveSessions == other.ActiveSessions
           && _busy == other._busy;

    public override bool Equals(object? obj) => obj is SpiState other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(TxBytes, RxBytes, Transfers, ErrorCount, ActualHz, ActiveSessions, _busy);

    public static bool operator ==(SpiState left, SpiState right) => left.Equals(right);

    public static bool operator !=(SpiState left, SpiState right) => !left.Equals(right);

    public override string ToString()
        => $"SpiState(Tx={TxBytes}, Rx={RxBytes}, Transfers={Transfers}, Hz={ActualHz}, Busy={Busy})";
}

/// <summary>
/// Managed wrapper for a NuttX Typed SPI slave session (<c>os_spi</c>).
/// </summary>
public sealed unsafe class SpiDevice : TypedDeviceBase
{
    private const int StackSegmentLimit = 8;

    private SpiDevice(uint handle)
        : base(handle)
    {
    }

    public static OsResult TryOpen(string path, in SpiSlaveConfig slave, out SpiDevice? device)
        => DeviceOpenHelper.TryOpenPathWithConfig(path, in slave, OsErrorDomain.Spi, &NativeSpi.OpenPath, &NativeSpi.Close, static h => new SpiDevice(h), out device);

    public static SpiDevice Open(string path, in SpiSlaveConfig slave)
        => DeviceOpenHelper.OpenPathWithConfig(path, in slave, OsErrorDomain.Spi, &NativeSpi.OpenPath, &NativeSpi.Close, static h => new SpiDevice(h));

    public static OsResult TryOpenAlias(
        string alias,
        in SpiSlaveConfig slave,
        out SpiDevice? device,
        bool optional = false)
        => DeviceOpenHelper.TryOpenAliasWithConfig(alias, optional, in slave, OsErrorDomain.Spi, &NativeSpi.Open, &NativeSpi.Close, static h => new SpiDevice(h), out device);

    public static SpiDevice OpenAlias(string alias, in SpiSlaveConfig slave)
        => DeviceOpenHelper.OpenAliasWithConfig(alias, in slave, OsErrorDomain.Spi, &NativeSpi.Open, &NativeSpi.Close, static h => new SpiDevice(h));

    public static OsResult TryOpen(
        DeviceDescriptor descriptor,
        in SpiSlaveConfig slave,
        out SpiDevice? device)
        => DeviceOpenHelper.TryOpenDescriptorWithConfig(descriptor, OsFamilyKind.Spi, in slave, OsErrorDomain.Spi, &NativeSpi.OpenDevice, &NativeSpi.Close, static h => new SpiDevice(h), out device);

    public static SpiDevice Open(DeviceDescriptor descriptor, in SpiSlaveConfig slave)
        => DeviceOpenHelper.OpenDescriptorWithConfig(descriptor, OsFamilyKind.Spi, in slave, OsErrorDomain.Spi, &NativeSpi.OpenDevice, &NativeSpi.Close, static h => new SpiDevice(h));

    public OsResult TryTransfer(ReadOnlySpan<byte> tx, Span<byte> rx, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Spi);
        }

        if (!tx.IsEmpty && !rx.IsEmpty && tx.Length != rx.Length)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Spi);
        }

        uint len = (uint)(!tx.IsEmpty ? tx.Length : rx.Length);
        fixed (byte* txPtr = tx)
        fixed (byte* rxPtr = rx)
        {
            return NativeSpi.Transfer(handle, txPtr, rxPtr, len, deadline);
        }
    }

    public OsResult TryTransfer(ReadOnlySpan<byte> tx, Span<byte> rx)
        => TryTransfer(tx, rx, OsDeadline.Infinite);

    public void Transfer(ReadOnlySpan<byte> tx, Span<byte> rx, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        if (!tx.IsEmpty && !rx.IsEmpty && tx.Length != rx.Length)
        {
            throw new ArgumentException("TX and RX spans must have equal length when both are non-empty.");
        }

        TryTransfer(tx, rx, deadline).ThrowIfFailed("SpiDevice.Transfer");
    }

    public void Transfer(ReadOnlySpan<byte> tx, Span<byte> rx)
        => Transfer(tx, rx, OsDeadline.Infinite);

    public OsResult TryTransferSequence(ReadOnlySpan<SpiTransferSegment> segments, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Spi);
        }

        fixed (SpiTransferSegment* segsPtr = segments)
        {
            return NativeSpi.TransferSeq(handle, segsPtr, (uint)segments.Length, deadline);
        }
    }

    public OsResult TryTransferSequence(ReadOnlySpan<SpiTransferSegment> segments)
        => TryTransferSequence(segments, OsDeadline.Infinite);

    public void TransferSequence(ReadOnlySpan<SpiTransferSegment> segments, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryTransferSequence(segments, deadline).ThrowIfFailed("SpiDevice.TransferSequence");
    }

    public void TransferSequence(ReadOnlySpan<SpiTransferSegment> segments)
        => TransferSequence(segments, OsDeadline.Infinite);

    public OsResult TryTransferSequence(ReadOnlySpan<SpiBufferSegment> segments, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Spi);
        }

        if (segments.IsEmpty)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Spi);
        }

        for (int i = 0; i < segments.Length; i++)
        {
            ref readonly SpiBufferSegment seg = ref segments[i];
            if ((seg.TxBuffer is null && seg.RxBuffer is null)
                || seg.Length < 0
                || (seg.TxBuffer is not null && seg.Length > seg.TxBuffer.Length)
                || (seg.RxBuffer is not null && seg.Length > seg.RxBuffer.Length))
            {
                return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Spi);
            }
        }

        if (segments.Length <= StackSegmentLimit)
        {
            SpiTransferSegment* stackSegs = stackalloc SpiTransferSegment[segments.Length];
            return TryTransferSequenceCore(handle, segments, stackSegs, deadline);
        }

        SpiTransferSegment[] rented = ArrayPool<SpiTransferSegment>.Shared.Rent(segments.Length);
        try
        {
            fixed (SpiTransferSegment* nativeSegs = rented)
            {
                return TryTransferSequenceCore(handle, segments, nativeSegs, deadline);
            }
        }
        finally
        {
            ArrayPool<SpiTransferSegment>.Shared.Return(rented);
        }
    }

    public OsResult TryTransferSequence(ReadOnlySpan<SpiBufferSegment> segments)
        => TryTransferSequence(segments, OsDeadline.Infinite);

    public void TransferSequence(ReadOnlySpan<SpiBufferSegment> segments, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryTransferSequence(segments, deadline).ThrowIfFailed("SpiDevice.TransferSequence");
    }

    public void TransferSequence(ReadOnlySpan<SpiBufferSegment> segments)
        => TransferSequence(segments, OsDeadline.Infinite);

    private static OsResult TryTransferSequenceCore(
        uint handle,
        ReadOnlySpan<SpiBufferSegment> segments,
        SpiTransferSegment* nativeSegs,
        OsDeadline deadline)
    {
        int pinnedSegments = 0;
        NativeBuffer? partialTx = null;
        try
        {
            for (int i = 0; i < segments.Length; i++)
            {
                ref readonly SpiBufferSegment seg = ref segments[i];
                nint txAddr = 0;
                if (seg.TxBuffer is not null)
                {
                    if (!seg.TxBuffer.TryPin(out txAddr))
                    {
                        return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Spi);
                    }

                    partialTx = seg.TxBuffer;
                }

                nint rxAddr = 0;
                if (seg.RxBuffer is not null && !seg.RxBuffer.TryPin(out rxAddr))
                {
                    return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Spi);
                }

                partialTx = null;
                pinnedSegments = i + 1;
                nativeSegs[i] = new SpiTransferSegment(txAddr, rxAddr, (uint)seg.Length, seg.KeepCsActive);
            }

            return NativeSpi.TransferSeq(handle, nativeSegs, (uint)segments.Length, deadline);
        }
        finally
        {
            partialTx?.Unpin();
            for (int i = pinnedSegments - 1; i >= 0; i--)
            {
                segments[i].RxBuffer?.Unpin();
                segments[i].TxBuffer?.Unpin();
            }
        }
    }

    public OsResult TrySend(ReadOnlySpan<byte> tx, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Spi);
        }

        fixed (byte* txPtr = tx)
        {
            return NativeSpi.Send(handle, txPtr, (uint)tx.Length, deadline);
        }
    }

    public OsResult TrySend(ReadOnlySpan<byte> tx)
        => TrySend(tx, OsDeadline.Infinite);

    public void Send(ReadOnlySpan<byte> tx, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TrySend(tx, deadline).ThrowIfFailed("SpiDevice.Send");
    }

    public void Send(ReadOnlySpan<byte> tx)
        => Send(tx, OsDeadline.Infinite);

    public OsResult TryReceive(Span<byte> rx, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Spi);
        }

        fixed (byte* rxPtr = rx)
        {
            return NativeSpi.Recv(handle, rxPtr, (uint)rx.Length, deadline);
        }
    }

    public OsResult TryReceive(Span<byte> rx)
        => TryReceive(rx, OsDeadline.Infinite);

    public void Receive(Span<byte> rx, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryReceive(rx, deadline).ThrowIfFailed("SpiDevice.Receive");
    }

    public void Receive(Span<byte> rx)
        => Receive(rx, OsDeadline.Infinite);

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.Spi, &NativeSpi.Abort);

    public void Abort()
        => AbortNative(&NativeSpi.Abort, "SpiDevice.Abort");

    public OsResult TryGetInfo(out SpiInfo info)
        => TryQueryNative(OsErrorDomain.Spi, &NativeSpi.GetInfo, out info);

    public SpiInfo GetInfo()
        => QueryNative<SpiInfo>(&NativeSpi.GetInfo, "SpiDevice.GetInfo");

    public OsResult TryGetState(out SpiState state)
        => TryQueryNative(OsErrorDomain.Spi, &NativeSpi.GetState, out state);

    public SpiState GetState()
        => QueryNative<SpiState>(&NativeSpi.GetState, "SpiDevice.GetState");

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeSpi.Close(handle, deadline);
}
