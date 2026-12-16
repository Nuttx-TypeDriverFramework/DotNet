using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

public enum UsbSpeed : uint
{
    Unknown = 0,
    Low = 1,
    Full = 2,
    High = 3
}

public enum UsbEndpointType : uint
{
    Control = 0,
    Isochronous = 1,
    Bulk = 2,
    Interrupt = 3
}

public enum UsbDirection : uint
{
    Out = 0x00,
    In = 0x80
}

public enum UsbDeviceBusState : uint
{
    Detached = 0,
    Attached = 1,
    Powered = 2,
    Default = 3,
    Address = 4,
    Configured = 5,
    Suspended = 6
}

/// <summary>
/// Blittable 8-byte USB 2.0 Standard Setup Packet mirroring C <c>os_usb_setup_packet</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct UsbSetupPacket : IEquatable<UsbSetupPacket>
{
    public readonly byte RequestType;
    public readonly byte Request;
    public readonly ushort Value;
    public readonly ushort Index;
    public readonly ushort Length;

    public UsbSetupPacket(byte requestType, byte request, ushort value, ushort index, ushort length)
    {
        RequestType = requestType;
        Request = request;
        Value = value;
        Index = index;
        Length = length;
    }

    public bool Equals(UsbSetupPacket other)
        => RequestType == other.RequestType
           && Request == other.Request
           && Value == other.Value
           && Index == other.Index
           && Length == other.Length;

    public override bool Equals(object? obj) => obj is UsbSetupPacket other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(RequestType, Request, Value, Index, Length);

    public static bool operator ==(UsbSetupPacket left, UsbSetupPacket right) => left.Equals(right);

    public static bool operator !=(UsbSetupPacket left, UsbSetupPacket right) => !left.Equals(right);

    public override string ToString()
        => $"UsbSetupPacket(Type=0x{RequestType:X2}, Req=0x{Request:X2}, Val=0x{Value:X4}, Idx=0x{Index:X4}, Len={Length})";
}

[Flags]
public enum UsbDeviceEventMask : uint
{
    None = 0,
    Connected = 1u << 0,
    Reset = 1u << 1,
    Configured = 1u << 2,
    Disconnected = 1u << 3,
    Suspended = 1u << 4,
    Resumed = 1u << 5,
    All = Connected | Reset | Configured | Disconnected | Suspended | Resumed
}

/// <summary>
/// Static USB device descriptor and controller capability snapshot mirroring C <c>os_usb_dev_info</c> (20 B).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct UsbDeviceInfo : IEquatable<UsbDeviceInfo>
{
    public readonly ushort VendorId;
    public readonly ushort ProductId;
    public readonly ushort BcdDevice;
    public readonly ushort Ep0MaxPacketSize;
    public readonly UsbSpeed MaxSpeed;
    public readonly byte MaxEndpoints;
    public readonly byte NumFunctions;
    private readonly byte _selfPowered;
    private readonly byte _remoteWakeupCapable;
    private readonly byte _dmaEnabled;

    public bool SelfPowered => _selfPowered != 0;

    public bool RemoteWakeupCapable => _remoteWakeupCapable != 0;

    public bool DmaEnabled => _dmaEnabled != 0;

    public bool Equals(UsbDeviceInfo other)
        => VendorId == other.VendorId
           && ProductId == other.ProductId
           && BcdDevice == other.BcdDevice
           && Ep0MaxPacketSize == other.Ep0MaxPacketSize
           && MaxSpeed == other.MaxSpeed
           && MaxEndpoints == other.MaxEndpoints
           && NumFunctions == other.NumFunctions
           && _selfPowered == other._selfPowered
           && _remoteWakeupCapable == other._remoteWakeupCapable
           && _dmaEnabled == other._dmaEnabled;

    public override bool Equals(object? obj) => obj is UsbDeviceInfo other && Equals(other);

    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(VendorId);
        hash.Add(ProductId);
        hash.Add(BcdDevice);
        hash.Add(Ep0MaxPacketSize);
        hash.Add(MaxSpeed);
        hash.Add(MaxEndpoints);
        hash.Add(NumFunctions);
        hash.Add(_selfPowered);
        hash.Add(_remoteWakeupCapable);
        hash.Add(_dmaEnabled);
        return hash.ToHashCode();
    }

    public static bool operator ==(UsbDeviceInfo left, UsbDeviceInfo right) => left.Equals(right);

    public static bool operator !=(UsbDeviceInfo left, UsbDeviceInfo right) => !left.Equals(right);

    public override string ToString()
        => $"UsbDeviceInfo(VID=0x{VendorId:X4}, PID=0x{ProductId:X4}, MaxSpeed={MaxSpeed}, Functions={NumFunctions})";
}

/// <summary>
/// Dynamic USB device bus state and telemetry snapshot mirroring C <c>os_usb_dev_state_info</c> (32 B).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct UsbDeviceStateInfo : IEquatable<UsbDeviceStateInfo>
{
    public readonly UsbDeviceBusState State;
    public readonly UsbSpeed Speed;
    private readonly byte _softConnected;
    public readonly byte Configuration;
    public readonly byte FunctionCount;
    public readonly uint EventSequence;
    public readonly uint ResetCount;
    public readonly uint Ep0SetupCount;
    public readonly uint Ep0StallCount;
    public readonly uint EpErrorCount;

    public bool SoftConnected => _softConnected != 0;

    public bool Equals(UsbDeviceStateInfo other)
        => State == other.State
           && Speed == other.Speed
           && _softConnected == other._softConnected
           && Configuration == other.Configuration
           && FunctionCount == other.FunctionCount
           && EventSequence == other.EventSequence
           && ResetCount == other.ResetCount
           && Ep0SetupCount == other.Ep0SetupCount
           && Ep0StallCount == other.Ep0StallCount
           && EpErrorCount == other.EpErrorCount;

    public override bool Equals(object? obj) => obj is UsbDeviceStateInfo other && Equals(other);

    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(State);
        hash.Add(Speed);
        hash.Add(_softConnected);
        hash.Add(Configuration);
        hash.Add(FunctionCount);
        hash.Add(EventSequence);
        hash.Add(ResetCount);
        hash.Add(Ep0SetupCount);
        hash.Add(Ep0StallCount);
        hash.Add(EpErrorCount);
        return hash.ToHashCode();
    }

    public static bool operator ==(UsbDeviceStateInfo left, UsbDeviceStateInfo right) => left.Equals(right);

    public static bool operator !=(UsbDeviceStateInfo left, UsbDeviceStateInfo right) => !left.Equals(right);

    public override string ToString()
        => $"UsbDeviceStateInfo(State={State}, Speed={Speed}, SoftConnected={SoftConnected}, Seq={EventSequence})";
}

/// <summary>
/// Typed USB Device controller wrapper for C <c>os_usb_dev</c>, including
/// sessionless state and event wait queries.
/// </summary>
public sealed unsafe class UsbDevice : TypedDeviceBase
{
    private UsbDevice(uint handle)
        : base(handle)
    {
    }

    public static OsResult TryOpen(string path, out UsbDevice? device)
        => DeviceOpenHelper.TryOpenPath(
            path,
            OsErrorDomain.Usb,
            &NativeUsbDev.OpenPath,
            &NativeUsbDev.Close,
            static h => new UsbDevice(h),
            out device);

    public static UsbDevice Open(string path)
        => DeviceOpenHelper.OpenPath(
            path,
            OsErrorDomain.Usb,
            &NativeUsbDev.OpenPath,
            &NativeUsbDev.Close,
            static h => new UsbDevice(h));

    public static OsResult TryOpenAlias(string alias, out UsbDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(
            alias,
            optional,
            OsErrorDomain.Usb,
            &NativeUsbDev.Open,
            &NativeUsbDev.Close,
            static h => new UsbDevice(h),
            out device);

    public static UsbDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(
            alias,
            OsErrorDomain.Usb,
            &NativeUsbDev.Open,
            &NativeUsbDev.Close,
            static h => new UsbDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out UsbDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(
            descriptor,
            OsFamilyKind.UsbDev,
            OsErrorDomain.Usb,
            &NativeUsbDev.OpenDevice,
            &NativeUsbDev.Close,
            static h => new UsbDevice(h),
            out device);

    public static UsbDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(
            descriptor,
            OsFamilyKind.UsbDev,
            OsErrorDomain.Usb,
            &NativeUsbDev.OpenDevice,
            &NativeUsbDev.Close,
            static h => new UsbDevice(h));

    public OsResult TryGetInfo(out UsbDeviceInfo info)
        => TryQueryNative(OsErrorDomain.Usb, &NativeUsbDev.GetInfo, out info);

    public UsbDeviceInfo GetInfo()
        => QueryNative<UsbDeviceInfo>(&NativeUsbDev.GetInfo, "UsbDevice.GetInfo");

    public OsResult TryConnect()
        => TryInvokeNative(OsErrorDomain.Usb, &NativeUsbDev.Connect);

    public void Connect()
        => InvokeNative(&NativeUsbDev.Connect, "UsbDevice.Connect");

    public OsResult TryDisconnect()
        => TryInvokeNative(OsErrorDomain.Usb, &NativeUsbDev.Disconnect);

    public void Disconnect()
        => InvokeNative(&NativeUsbDev.Disconnect, "UsbDevice.Disconnect");

    public OsResult TrySetSerialString(string? asciiSerial)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Usb);
        }

        if (asciiSerial is null)
        {
            return NativeUsbDev.SetSerialString(handle, null);
        }

        if (asciiSerial.IndexOf('\0') >= 0)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Usb);
        }

        return Utf8PathHelper.WithUtf8NullTerminated(
            asciiSerial,
            handle,
            static (byte* serialPtr, uint h) => NativeUsbDev.SetSerialString(h, serialPtr));
    }

    public void SetSerialString(string? asciiSerial)
    {
        _ = GetHandleOrThrow();
        TrySetSerialString(asciiSerial).ThrowIfFailed("UsbDevice.SetSerialString");
    }

    /* ===== Sessionless static state & event wait queries ===== */

    public static OsResult TryGetState(string path, out UsbDeviceStateInfo state)
    {
        state = default;
        UsbDeviceStateInfo raw = default;
        OsResult res = Utf8PathHelper.TryWithDevicePath(
            path,
            OsErrorDomain.Usb,
            ref raw,
            static (byte* pathPtr, ref UsbDeviceStateInfo outState) =>
            {
                fixed (UsbDeviceStateInfo* statePtr = &outState)
                {
                    return NativeUsbDev.GetStatePath(pathPtr, statePtr);
                }
            });

        if (res.IsOk)
        {
            state = raw;
        }

        return res;
    }

    public static UsbDeviceStateInfo GetState(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        TryGetState(path, out UsbDeviceStateInfo state)
            .ThrowIfFailed($"UsbDevice.GetState({path})");
        return state;
    }

    public static OsResult TryGetStateAlias(string alias, out UsbDeviceStateInfo state, bool optional = false)
    {
        state = default;
        UsbDeviceStateInfo raw = default;
        OsResult res = Utf8PathHelper.WithNativeAlias(
            alias,
            optional,
            OsErrorDomain.Usb,
            ref raw,
            static (NativeAlias* nativeAlias, ref UsbDeviceStateInfo outState) =>
            {
                fixed (UsbDeviceStateInfo* statePtr = &outState)
                {
                    return NativeUsbDev.GetState(nativeAlias, statePtr);
                }
            });

        if (res.IsOk)
        {
            state = raw;
        }

        return res;
    }

    public static UsbDeviceStateInfo GetStateAlias(string alias)
    {
        ArgumentNullException.ThrowIfNull(alias);
        TryGetStateAlias(alias, out UsbDeviceStateInfo state, optional: false)
            .ThrowIfFailed($"UsbDevice.GetStateAlias({alias})");
        return state;
    }

    public static OsResult TryGetState(DeviceDescriptor descriptor, out UsbDeviceStateInfo state)
    {
        state = default;
        if (!descriptor.IsValid)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Usb);
        }

        if (descriptor.Family != OsFamilyKind.UsbDev)
        {
            return OsResult.FromError(OsStatusCode.TypeMismatch, OsErrorDomain.Usb);
        }

        UsbDeviceStateInfo raw = default;
        OsResult res = NativeUsbDev.GetStateDevice(descriptor.NativeHandle, &raw);
        if (res.IsOk)
        {
            state = raw;
        }

        return res;
    }

    public static UsbDeviceStateInfo GetState(DeviceDescriptor descriptor)
    {
        TryGetState(descriptor, out UsbDeviceStateInfo state)
            .ThrowIfFailed($"UsbDevice.GetState({descriptor.Name})");
        return state;
    }

    public static OsResult TryWaitEvent(
        string path,
        UsbDeviceEventMask eventMask,
        ref uint sequence,
        OsDeadline deadline,
        out UsbDeviceEventMask events)
    {
        events = UsbDeviceEventMask.None;
        var state = new WaitEventState((uint)eventMask, sequence, deadline);
        OsResult res = Utf8PathHelper.TryWithDevicePath(
            path,
            OsErrorDomain.Usb,
            ref state,
            static (byte* pathPtr, ref WaitEventState s) =>
            {
                uint seq = s.Sequence;
                uint outEv = 0;
                OsResult r = NativeUsbDev.WaitEventPath(pathPtr, s.EventMask, &seq, s.Deadline, &outEv);
                s.Sequence = seq;
                s.Events = outEv;
                return r;
            });

        sequence = state.Sequence;
        if (res.IsOk)
        {
            events = (UsbDeviceEventMask)state.Events;
        }

        return res;
    }

    public static OsResult TryWaitEvent(
        string path,
        UsbDeviceEventMask eventMask,
        ref uint sequence,
        out UsbDeviceEventMask events)
        => TryWaitEvent(path, eventMask, ref sequence, OsDeadline.Infinite, out events);

    public static UsbDeviceEventMask WaitEvent(
        string path,
        UsbDeviceEventMask eventMask,
        ref uint sequence,
        OsDeadline deadline)
    {
        ArgumentNullException.ThrowIfNull(path);
        TryWaitEvent(path, eventMask, ref sequence, deadline, out UsbDeviceEventMask events)
            .ThrowIfFailed($"UsbDevice.WaitEvent({path})");
        return events;
    }

    public static UsbDeviceEventMask WaitEvent(
        string path,
        UsbDeviceEventMask eventMask,
        ref uint sequence)
        => WaitEvent(path, eventMask, ref sequence, OsDeadline.Infinite);

    public static OsResult TryWaitEventAlias(
        string alias,
        UsbDeviceEventMask eventMask,
        ref uint sequence,
        OsDeadline deadline,
        out UsbDeviceEventMask events,
        bool optional = false)
    {
        events = UsbDeviceEventMask.None;
        var state = new WaitEventState((uint)eventMask, sequence, deadline);
        OsResult res = Utf8PathHelper.WithNativeAlias(
            alias,
            optional,
            OsErrorDomain.Usb,
            ref state,
            static (NativeAlias* nativeAlias, ref WaitEventState s) =>
            {
                uint seq = s.Sequence;
                uint outEv = 0;
                OsResult r = NativeUsbDev.WaitEvent(nativeAlias, s.EventMask, &seq, s.Deadline, &outEv);
                s.Sequence = seq;
                s.Events = outEv;
                return r;
            });

        sequence = state.Sequence;
        if (res.IsOk)
        {
            events = (UsbDeviceEventMask)state.Events;
        }

        return res;
    }

    public static OsResult TryWaitEventAlias(
        string alias,
        UsbDeviceEventMask eventMask,
        ref uint sequence,
        out UsbDeviceEventMask events,
        bool optional = false)
        => TryWaitEventAlias(alias, eventMask, ref sequence, OsDeadline.Infinite, out events, optional);

    public static UsbDeviceEventMask WaitEventAlias(
        string alias,
        UsbDeviceEventMask eventMask,
        ref uint sequence,
        OsDeadline deadline)
    {
        ArgumentNullException.ThrowIfNull(alias);
        TryWaitEventAlias(alias, eventMask, ref sequence, deadline, out UsbDeviceEventMask events, optional: false)
            .ThrowIfFailed($"UsbDevice.WaitEventAlias({alias})");
        return events;
    }

    public static UsbDeviceEventMask WaitEventAlias(
        string alias,
        UsbDeviceEventMask eventMask,
        ref uint sequence)
        => WaitEventAlias(alias, eventMask, ref sequence, OsDeadline.Infinite);

    public static OsResult TryWaitEvent(
        DeviceDescriptor descriptor,
        UsbDeviceEventMask eventMask,
        ref uint sequence,
        OsDeadline deadline,
        out UsbDeviceEventMask events)
    {
        events = UsbDeviceEventMask.None;
        if (!descriptor.IsValid)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Usb);
        }

        if (descriptor.Family != OsFamilyKind.UsbDev)
        {
            return OsResult.FromError(OsStatusCode.TypeMismatch, OsErrorDomain.Usb);
        }

        uint seq = sequence;
        uint outEv = 0;
        OsResult res = NativeUsbDev.WaitEventDevice(descriptor.NativeHandle, (uint)eventMask, &seq, deadline, &outEv);
        sequence = seq;
        if (res.IsOk)
        {
            events = (UsbDeviceEventMask)outEv;
        }

        return res;
    }

    public static OsResult TryWaitEvent(
        DeviceDescriptor descriptor,
        UsbDeviceEventMask eventMask,
        ref uint sequence,
        out UsbDeviceEventMask events)
        => TryWaitEvent(descriptor, eventMask, ref sequence, OsDeadline.Infinite, out events);

    public static UsbDeviceEventMask WaitEvent(
        DeviceDescriptor descriptor,
        UsbDeviceEventMask eventMask,
        ref uint sequence,
        OsDeadline deadline)
    {
        TryWaitEvent(descriptor, eventMask, ref sequence, deadline, out UsbDeviceEventMask events)
            .ThrowIfFailed($"UsbDevice.WaitEvent({descriptor.Name})");
        return events;
    }

    public static UsbDeviceEventMask WaitEvent(
        DeviceDescriptor descriptor,
        UsbDeviceEventMask eventMask,
        ref uint sequence)
        => WaitEvent(descriptor, eventMask, ref sequence, OsDeadline.Infinite);

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeUsbDev.Close(handle, deadline);

    private struct WaitEventState(uint eventMask, uint sequence, OsDeadline deadline)
    {
        public readonly uint EventMask = eventMask;
        public readonly OsDeadline Deadline = deadline;
        public uint Sequence = sequence;
        public uint Events;
    }
}
