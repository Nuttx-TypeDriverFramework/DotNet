using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

[Flags]
public enum CanFrameFlags : uint
{
    None = 0u,
    Extended = 1u << 0,
    Rtr = 1u << 1,
    Fd = 1u << 2,
    Brs = 1u << 3,
    Esi = 1u << 4
}

public enum CanMode : uint
{
    Normal = 0u,
    ListenOnly = 1u,
    InternalLoopback = 2u,
    ExternalLoopback = 3u
}

public enum CanIdType : uint
{
    Standard = 0u,
    Extended = 1u
}

public enum CanFilterKind : uint
{
    Mask = 0u,
    Range = 1u,
    Dual = 2u
}

public enum CanFilterAction : uint
{
    Accept = 0u,
    Reject = 1u
}

public enum CanNonMatchPolicy : uint
{
    Reject = 0u,
    Accept = 1u
}

public enum CanBusState : uint
{
    Stopped = 0u,
    ErrorActive = 1u,
    ErrorWarning = 2u,
    ErrorPassive = 3u,
    BusOff = 4u
}

public enum CanLastErrorCode : uint
{
    None = 0u,
    Stuff = 1u,
    Form = 2u,
    Ack = 3u,
    Bit1 = 4u,
    Bit0 = 5u,
    Crc = 6u
}

public enum CanErrorDetail : uint
{
    None = 0u,
    BusOff = 1u,
    ListenOnly = 2u,
    FdUnsupported = 3u,
    InvalidDlc = 4u,
    FilterCapacity = 5u,
    Protocol = 6u,
    RxOverrun = 7u
}

[Flags]
public enum CanEventMask : uint
{
    None = 0u,
    RxReady = 1u << 0,
    TxComplete = 1u << 1,
    ErrorWarning = 1u << 2,
    ErrorPassive = 1u << 3,
    BusOff = 1u << 4,
    RxOverrun = 1u << 5,
    All = RxReady | TxComplete | ErrorWarning | ErrorPassive | BusOff | RxOverrun
}

/// <summary>
/// Inline 64-byte blittable CAN / CAN-FD payload storage.
/// </summary>
[InlineArray(CanFrame.MaxDataLength)]
public struct CanDataBuffer
{
    private byte _element0;
}

/// <summary>
/// Exact 88-byte blittable CAN / CAN-FD frame mirroring C <c>os_can_frame</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct CanFrame
{
    public const int MaxDataLength = 64;
    public const int ClassicMaxLength = 8;
    public const uint StandardIdMax = 0x7FFu;
    public const uint ExtendedIdMax = 0x1FFFFFFFu;
    public const byte FilterIndexNone = 0xFF;

    public ulong TimestampNs;
    public uint Id;
    public CanFrameFlags Flags;
    public ushort HwTimestamp;
    public byte Length;
    public byte FilterIndex;
    public CanDataBuffer Data;
    private byte _reserved0;
    private byte _reserved1;
    private byte _reserved2;
    private byte _reserved3;

    public static CanFrame Create(uint id, ReadOnlySpan<byte> payload, CanFrameFlags flags = CanFrameFlags.None)
    {
        if (payload.Length > MaxDataLength)
        {
            throw new ArgumentOutOfRangeException(
                nameof(payload),
                $"CAN payload length cannot exceed {MaxDataLength} bytes.");
        }

        CanFrame frame = default;
        frame.Id = id;
        frame.Flags = flags;
        frame.Length = (byte)payload.Length;
        frame.FilterIndex = FilterIndexNone;
        payload.CopyTo(frame.Data);
        return frame;
    }

    [UnscopedRef]
    public Span<byte> AsDataSpan()
        => ((Span<byte>)Data).Slice(0, Math.Min((int)Length, MaxDataLength));

    [UnscopedRef]
    public readonly ReadOnlySpan<byte> AsReadOnlyDataSpan()
        => ((ReadOnlySpan<byte>)Data).Slice(0, Math.Min((int)Length, MaxDataLength));

    public static byte DlcToLength(byte dlc, bool isFd)
    {
        if (!isFd)
        {
            return dlc > ClassicMaxLength ? (byte)ClassicMaxLength : dlc;
        }

        return dlc switch
        {
            <= 8 => dlc,
            9 => 12,
            10 => 16,
            11 => 20,
            12 => 24,
            13 => 32,
            14 => 48,
            _ => (byte)MaxDataLength
        };
    }

    public static bool TryLengthToDlc(byte length, bool isFd, out byte dlc)
    {
        if (length <= ClassicMaxLength)
        {
            dlc = length;
            return true;
        }

        if (!isFd)
        {
            dlc = 0;
            return false;
        }

        switch (length)
        {
            case 12: dlc = 9; return true;
            case 16: dlc = 10; return true;
            case 20: dlc = 11; return true;
            case 24: dlc = 12; return true;
            case 32: dlc = 13; return true;
            case 48: dlc = 14; return true;
            case 64: dlc = 15; return true;
            default: dlc = 0; return false;
        }
    }

    public readonly override string ToString()
        => $"CanFrame(Id=0x{Id:X}, Len={Length}, Flags={Flags})";
}

/// <summary>
/// Blittable 20-byte CAN hardware acceptance filter mirroring C <c>os_can_filter</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct CanFilter : IEquatable<CanFilter>
{
    public readonly CanIdType IdType;
    public readonly CanFilterKind Kind;
    public readonly CanFilterAction Action;
    public readonly uint Id1;
    public readonly uint Id2;

    public CanFilter(
        CanIdType idType,
        CanFilterKind kind,
        CanFilterAction action,
        uint id1,
        uint id2)
    {
        IdType = idType;
        Kind = kind;
        Action = action;
        Id1 = id1;
        Id2 = id2;
    }

    public bool Equals(CanFilter other)
        => IdType == other.IdType
           && Kind == other.Kind
           && Action == other.Action
           && Id1 == other.Id1
           && Id2 == other.Id2;

    public override bool Equals(object? obj) => obj is CanFilter other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(IdType, Kind, Action, Id1, Id2);

    public static bool operator ==(CanFilter left, CanFilter right) => left.Equals(right);

    public static bool operator !=(CanFilter left, CanFilter right) => !left.Equals(right);

    public override string ToString()
        => $"CanFilter({IdType}, {Kind}, {Action}, 0x{Id1:X}, 0x{Id2:X})";
}

/// <summary>
/// Blittable 12-byte CAN global non-matching policy mirroring C <c>os_can_global_filter</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct CanGlobalFilter : IEquatable<CanGlobalFilter>
{
    public readonly CanNonMatchPolicy NonMatchingStd;
    public readonly CanNonMatchPolicy NonMatchingExt;
    private readonly byte _rejectRemoteStd;
    private readonly byte _rejectRemoteExt;

    public CanGlobalFilter(
        CanNonMatchPolicy nonMatchingStd,
        CanNonMatchPolicy nonMatchingExt,
        bool rejectRemoteStd = false,
        bool rejectRemoteExt = false)
    {
        NonMatchingStd = nonMatchingStd;
        NonMatchingExt = nonMatchingExt;
        _rejectRemoteStd = rejectRemoteStd ? (byte)1 : (byte)0;
        _rejectRemoteExt = rejectRemoteExt ? (byte)1 : (byte)0;
    }

    public static CanGlobalFilter Default => new(CanNonMatchPolicy.Reject, CanNonMatchPolicy.Reject);

    public bool RejectRemoteStd => _rejectRemoteStd != 0;

    public bool RejectRemoteExt => _rejectRemoteExt != 0;

    public bool Equals(CanGlobalFilter other)
        => NonMatchingStd == other.NonMatchingStd
           && NonMatchingExt == other.NonMatchingExt
           && _rejectRemoteStd == other._rejectRemoteStd
           && _rejectRemoteExt == other._rejectRemoteExt;

    public override bool Equals(object? obj) => obj is CanGlobalFilter other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(NonMatchingStd, NonMatchingExt, _rejectRemoteStd, _rejectRemoteExt);

    public static bool operator ==(CanGlobalFilter left, CanGlobalFilter right) => left.Equals(right);

    public static bool operator !=(CanGlobalFilter left, CanGlobalFilter right) => !left.Equals(right);

    public override string ToString()
        => $"CanGlobalFilter(Std={NonMatchingStd}, Ext={NonMatchingExt}, RejRtrStd={RejectRemoteStd}, RejRtrExt={RejectRemoteExt})";
}

/// <summary>
/// Blittable 16-byte static CAN capability snapshot mirroring C <c>os_can_info</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct CanInfo : IEquatable<CanInfo>
{
    public readonly uint NominalBps;
    public readonly uint DataBps;
    public readonly ushort StdFilterCapacity;
    public readonly ushort ExtFilterCapacity;
    public readonly byte MaxPayloadBytes;
    private readonly byte _fdEnabled;
    private readonly byte _brsEnabled;

    public bool FdEnabled => _fdEnabled != 0;

    public bool BrsEnabled => _brsEnabled != 0;

    public bool Equals(CanInfo other)
        => NominalBps == other.NominalBps
           && DataBps == other.DataBps
           && StdFilterCapacity == other.StdFilterCapacity
           && ExtFilterCapacity == other.ExtFilterCapacity
           && MaxPayloadBytes == other.MaxPayloadBytes
           && _fdEnabled == other._fdEnabled
           && _brsEnabled == other._brsEnabled;

    public override bool Equals(object? obj) => obj is CanInfo other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(
            NominalBps,
            DataBps,
            StdFilterCapacity,
            ExtFilterCapacity,
            MaxPayloadBytes,
            _fdEnabled,
            _brsEnabled);

    public static bool operator ==(CanInfo left, CanInfo right) => left.Equals(right);

    public static bool operator !=(CanInfo left, CanInfo right) => !left.Equals(right);

    public override string ToString()
        => $"CanInfo(Nom={NominalBps}bps, Data={DataBps}bps, Fd={FdEnabled}, Brs={BrsEnabled})";
}

/// <summary>
/// Exact 64-byte dynamic CAN telemetry snapshot mirroring C <c>os_can_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct CanState : IEquatable<CanState>
{
    public readonly CanBusState BusState;
    public readonly CanMode Mode;
    public readonly byte TransmitErrorCount;
    public readonly byte ReceiveErrorCount;
    public readonly byte TdcValue;
    public readonly CanLastErrorCode LastErrorCode;
    public readonly CanLastErrorCode DataLastErrorCode;
    public readonly uint RxQueuedFrames;
    public readonly ulong RxFrames;
    public readonly ulong TxFrames;
    public readonly uint RxHwOverrunCount;
    public readonly uint RxSwDropCount;
    public readonly uint TxAbortCount;
    public readonly uint ErrorWarningCount;
    public readonly uint ErrorPassiveCount;
    public readonly uint BusOffCount;

    public bool Equals(CanState other)
        => BusState == other.BusState
           && Mode == other.Mode
           && TransmitErrorCount == other.TransmitErrorCount
           && ReceiveErrorCount == other.ReceiveErrorCount
           && TdcValue == other.TdcValue
           && LastErrorCode == other.LastErrorCode
           && DataLastErrorCode == other.DataLastErrorCode
           && RxQueuedFrames == other.RxQueuedFrames
           && RxFrames == other.RxFrames
           && TxFrames == other.TxFrames
           && RxHwOverrunCount == other.RxHwOverrunCount
           && RxSwDropCount == other.RxSwDropCount
           && TxAbortCount == other.TxAbortCount
           && ErrorWarningCount == other.ErrorWarningCount
           && ErrorPassiveCount == other.ErrorPassiveCount
           && BusOffCount == other.BusOffCount;

    public override bool Equals(object? obj) => obj is CanState other && Equals(other);

    public override int GetHashCode()
    {
        HashCode hc = default;
        hc.Add(BusState);
        hc.Add(Mode);
        hc.Add(TransmitErrorCount);
        hc.Add(ReceiveErrorCount);
        hc.Add(TdcValue);
        hc.Add(LastErrorCode);
        hc.Add(DataLastErrorCode);
        hc.Add(RxQueuedFrames);
        hc.Add(RxFrames);
        hc.Add(TxFrames);
        hc.Add(RxHwOverrunCount);
        hc.Add(RxSwDropCount);
        hc.Add(TxAbortCount);
        hc.Add(ErrorWarningCount);
        hc.Add(ErrorPassiveCount);
        hc.Add(BusOffCount);
        return hc.ToHashCode();
    }

    public static bool operator ==(CanState left, CanState right) => left.Equals(right);

    public static bool operator !=(CanState left, CanState right) => !left.Equals(right);

    public override string ToString()
        => $"CanState(Bus={BusState}, Mode={Mode}, Rx={RxFrames}, Tx={TxFrames}, TEC={TransmitErrorCount}, REC={ReceiveErrorCount})";
}

/// <summary>
/// Managed wrapper for a NuttX Typed CAN / CAN-FD session (<c>os_can</c>).
/// Subscribe to CAN bus events via <see cref="OsWaitset.Bind(CanDevice, CanEventMask, ulong, WaitsetFlags)"/>.
/// </summary>
public sealed unsafe class CanDevice : TypedDeviceBase
{
    private CanDevice(uint handle)
        : base(handle)
    {
    }

    public static CanErrorDetail GetErrorDetail(OsResult result)
        => result.Domain == OsErrorDomain.Can
            ? (CanErrorDetail)result.Detail
            : CanErrorDetail.None;

    public static OsResult TryOpen(string path, out CanDevice? device)
        => DeviceOpenHelper.TryOpenPath(path, OsErrorDomain.Can, &NativeCan.OpenPath, &NativeCan.Close, static h => new CanDevice(h), out device);

    public static CanDevice Open(string path)
        => DeviceOpenHelper.OpenPath(path, OsErrorDomain.Can, &NativeCan.OpenPath, &NativeCan.Close, static h => new CanDevice(h));

    public static OsResult TryOpenAlias(string alias, out CanDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(alias, optional, OsErrorDomain.Can, &NativeCan.Open, &NativeCan.Close, static h => new CanDevice(h), out device);

    public static CanDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(alias, OsErrorDomain.Can, &NativeCan.Open, &NativeCan.Close, static h => new CanDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out CanDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(descriptor, OsFamilyKind.Can, OsErrorDomain.Can, &NativeCan.OpenDevice, &NativeCan.Close, static h => new CanDevice(h), out device);

    public static CanDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(descriptor, OsFamilyKind.Can, OsErrorDomain.Can, &NativeCan.OpenDevice, &NativeCan.Close, static h => new CanDevice(h));

    public OsResult TrySend(in CanFrame frame, OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Can);
        }

        CanFrame copy = frame;
        return NativeCan.Send(handle, &copy, deadline);
    }

    public OsResult TrySend(in CanFrame frame)
        => TrySend(in frame, OsDeadline.Infinite);

    public void Send(in CanFrame frame, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TrySend(in frame, deadline).ThrowIfFailed("CanDevice.Send");
    }

    public void Send(in CanFrame frame)
        => Send(in frame, OsDeadline.Infinite);

    public OsResult TryDrain(OsDeadline deadline)
        => TryInvokeWithDeadline(OsErrorDomain.Can, &NativeCan.Drain, deadline);

    public OsResult TryDrain()
        => TryDrain(OsDeadline.Infinite);

    public void Drain(OsDeadline deadline)
        => InvokeWithDeadline(&NativeCan.Drain, deadline, "CanDevice.Drain");

    public void Drain()
        => Drain(OsDeadline.Infinite);

    public OsResult TryRead(OsDeadline deadline, out CanFrame frame)
        => TryQueryWithDeadline(OsErrorDomain.Can, &NativeCan.Read, deadline, out frame);

    public OsResult TryRead(out CanFrame frame)
        => TryRead(OsDeadline.Infinite, out frame);

    public CanFrame Read(OsDeadline deadline)
        => QueryWithDeadline<CanFrame>(&NativeCan.Read, deadline, "CanDevice.Read");

    public CanFrame Read()
        => Read(OsDeadline.Infinite);

    public OsResult TryReadBatch(Span<CanFrame> destination, OsDeadline deadline, out int count)
    {
        count = 0;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Can);
        }

        uint outCount = 0u;
        fixed (CanFrame* ptr = destination)
        {
            OsResult res = NativeCan.ReadBatch(
                handle,
                ptr,
                (uint)destination.Length,
                deadline,
                &outCount);
            if (res.IsOk)
            {
                count = checked((int)outCount);
            }

            return res;
        }
    }

    public OsResult TryReadBatch(Span<CanFrame> destination, out int count)
        => TryReadBatch(destination, OsDeadline.Infinite, out count);

    public int ReadBatch(Span<CanFrame> destination, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryReadBatch(destination, deadline, out int count).ThrowIfFailed("CanDevice.ReadBatch");
        return count;
    }

    public int ReadBatch(Span<CanFrame> destination)
        => ReadBatch(destination, OsDeadline.Infinite);

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.Can, &NativeCan.Abort);

    public void Abort()
        => AbortNative(&NativeCan.Abort, "CanDevice.Abort");

    public OsResult TrySetFilters(ReadOnlySpan<CanFilter> filters, in CanGlobalFilter globalPolicy)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Can);
        }

        CanGlobalFilter policyCopy = globalPolicy;
        fixed (CanFilter* filtersPtr = filters)
        {
            return NativeCan.SetFilters(handle, filtersPtr, (uint)filters.Length, &policyCopy);
        }
    }

    public OsResult TrySetFilters(ReadOnlySpan<CanFilter> filters)
    {
        CanGlobalFilter defaultPolicy = CanGlobalFilter.Default;
        return TrySetFilters(filters, in defaultPolicy);
    }

    public void SetFilters(ReadOnlySpan<CanFilter> filters, in CanGlobalFilter globalPolicy)
    {
        _ = GetHandleOrThrow();
        TrySetFilters(filters, in globalPolicy).ThrowIfFailed("CanDevice.SetFilters");
    }

    public void SetFilters(ReadOnlySpan<CanFilter> filters)
    {
        CanGlobalFilter defaultPolicy = CanGlobalFilter.Default;
        SetFilters(filters, in defaultPolicy);
    }

    public OsResult TrySetMode(CanMode mode)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Can);
        }

        return NativeCan.SetMode(handle, mode);
    }

    public void SetMode(CanMode mode)
    {
        _ = GetHandleOrThrow();
        TrySetMode(mode).ThrowIfFailed("CanDevice.SetMode");
    }

    public OsResult TryRecoverBusOff(OsDeadline deadline)
        => TryInvokeWithDeadline(OsErrorDomain.Can, &NativeCan.RecoverBusOff, deadline);

    public OsResult TryRecoverBusOff()
        => TryRecoverBusOff(OsDeadline.Infinite);

    public void RecoverBusOff(OsDeadline deadline)
        => InvokeWithDeadline(&NativeCan.RecoverBusOff, deadline, "CanDevice.RecoverBusOff");

    public void RecoverBusOff()
        => RecoverBusOff(OsDeadline.Infinite);

    public OsResult TryGetInfo(out CanInfo info)
        => TryQueryNative(OsErrorDomain.Can, &NativeCan.GetInfo, out info);

    public CanInfo GetInfo()
        => QueryNative<CanInfo>(&NativeCan.GetInfo, "CanDevice.GetInfo");

    public OsResult TryGetState(out CanState state)
        => TryQueryNative(OsErrorDomain.Can, &NativeCan.GetState, out state);

    public CanState GetState()
        => QueryNative<CanState>(&NativeCan.GetState, "CanDevice.GetState");

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeCan.Close(handle, deadline);
}
