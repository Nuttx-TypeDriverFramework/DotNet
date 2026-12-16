using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

[Flags]
public enum UsbMscEventMask : uint
{
    None = 0,
    Attached = 1u << 0,
    Detached = 1u << 1,
    Ejected = 1u << 2,
    MediaLost = 1u << 3,
    Disconnected = 1u << 4,
    All = Attached | Detached | Ejected | MediaLost | Disconnected
}

/// <summary>
/// Static USB Mass Storage (BOT) endpoint, inquiry, and buffer snapshot.
/// </summary>
public readonly record struct UsbMscInfo(
    uint IoBufferBytes,
    uint BotBufferBytes,
    ushort MaxPacketSize,
    byte InterfaceNumber,
    byte InEndpoint,
    byte OutEndpoint,
    byte LunCount,
    string Vendor,
    string Product,
    string Revision)
{
    internal static unsafe UsbMscInfo FromNative(in NativeUsbMscInfo raw)
    {
        fixed (byte* vendorPtr = raw.Vendor)
        fixed (byte* productPtr = raw.Product)
        fixed (byte* revisionPtr = raw.Revision)
        {
            return new UsbMscInfo(
                IoBufferBytes: raw.IoBufBytes,
                BotBufferBytes: raw.BotBufBytes,
                MaxPacketSize: raw.MaxPacketSize,
                InterfaceNumber: raw.InterfaceNumber,
                InEndpoint: raw.InEndpoint,
                OutEndpoint: raw.OutEndpoint,
                LunCount: raw.LunCount,
                Vendor: NativeStringHelper.DecodeFixedUtf8(vendorPtr, 9),
                Product: NativeStringHelper.DecodeFixedUtf8(productPtr, 17),
                Revision: NativeStringHelper.DecodeFixedUtf8(revisionPtr, 5));
        }
    }
}

/// <summary>
/// Dynamic 56-byte USB Mass Storage status snapshot mirroring C <c>os_usb_msc_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct UsbMscState : IEquatable<UsbMscState>
{
    private readonly byte _configured;
    private readonly byte _mediaAttached;
    private readonly byte _readOnly;
    private readonly byte _hostEjected;
    private readonly byte _serviceRunning;
    public readonly ushort ActiveMaxPacketSize;
    public readonly ulong SectorCount;
    public readonly uint SectorBytes;
    public readonly ulong ReadSectors;
    public readonly ulong WriteSectors;
    public readonly uint CommandCount;
    public readonly uint ErrorCount;
    public readonly uint ResetCount;

    public bool Configured => _configured != 0;

    public bool MediaAttached => _mediaAttached != 0;

    public bool ReadOnly => _readOnly != 0;

    public bool HostEjected => _hostEjected != 0;

    public bool ServiceRunning => _serviceRunning != 0;

    public bool Equals(UsbMscState other)
        => _configured == other._configured
           && _mediaAttached == other._mediaAttached
           && _readOnly == other._readOnly
           && _hostEjected == other._hostEjected
           && _serviceRunning == other._serviceRunning
           && ActiveMaxPacketSize == other.ActiveMaxPacketSize
           && SectorCount == other.SectorCount
           && SectorBytes == other.SectorBytes
           && ReadSectors == other.ReadSectors
           && WriteSectors == other.WriteSectors
           && CommandCount == other.CommandCount
           && ErrorCount == other.ErrorCount
           && ResetCount == other.ResetCount;

    public override bool Equals(object? obj) => obj is UsbMscState other && Equals(other);

    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(_configured);
        hash.Add(_mediaAttached);
        hash.Add(_readOnly);
        hash.Add(_hostEjected);
        hash.Add(_serviceRunning);
        hash.Add(ActiveMaxPacketSize);
        hash.Add(SectorCount);
        hash.Add(SectorBytes);
        hash.Add(ReadSectors);
        hash.Add(WriteSectors);
        hash.Add(CommandCount);
        hash.Add(ErrorCount);
        hash.Add(ResetCount);
        return hash.ToHashCode();
    }

    public static bool operator ==(UsbMscState left, UsbMscState right) => left.Equals(right);

    public static bool operator !=(UsbMscState left, UsbMscState right) => !left.Equals(right);

    public override string ToString()
        => $"UsbMscState(Configured={Configured}, MediaAttached={MediaAttached}, ServiceRunning={ServiceRunning}, Sectors={SectorCount})";
}

/// <summary>
/// Blittable 8-byte background BOT service configuration mirroring C <c>os_usb_msc_service_config</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct UsbMscServiceConfig : IEquatable<UsbMscServiceConfig>
{
    public int Priority;
    public uint StackBytes;

    public UsbMscServiceConfig(int priority = 0, uint stackBytes = 0)
    {
        Priority = priority;
        StackBytes = stackBytes;
    }

    public readonly bool Equals(UsbMscServiceConfig other)
        => Priority == other.Priority && StackBytes == other.StackBytes;

    public override readonly bool Equals(object? obj) => obj is UsbMscServiceConfig other && Equals(other);

    public override readonly int GetHashCode() => HashCode.Combine(Priority, StackBytes);

    public static bool operator ==(UsbMscServiceConfig left, UsbMscServiceConfig right) => left.Equals(right);

    public static bool operator !=(UsbMscServiceConfig left, UsbMscServiceConfig right) => !left.Equals(right);

    public override readonly string ToString()
        => $"UsbMscServiceConfig(Priority={Priority}, StackBytes={StackBytes})";
}

/// <summary>
/// Typed USB Mass Storage Class (BOT + SCSI) device wrapper for C <c>os_usb_msc</c>.
/// </summary>
public sealed unsafe class UsbMscDevice : TypedDeviceBase
{
    private UsbMscDevice(uint handle)
        : base(handle)
    {
    }

    public static OsResult TryOpen(string path, out UsbMscDevice? device)
        => DeviceOpenHelper.TryOpenPath(
            path,
            OsErrorDomain.Usb,
            &NativeUsbMsc.OpenPath,
            &NativeUsbMsc.Close,
            static h => new UsbMscDevice(h),
            out device);

    public static UsbMscDevice Open(string path)
        => DeviceOpenHelper.OpenPath(
            path,
            OsErrorDomain.Usb,
            &NativeUsbMsc.OpenPath,
            &NativeUsbMsc.Close,
            static h => new UsbMscDevice(h));

    public static OsResult TryOpenAlias(string alias, out UsbMscDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(
            alias,
            optional,
            OsErrorDomain.Usb,
            &NativeUsbMsc.Open,
            &NativeUsbMsc.Close,
            static h => new UsbMscDevice(h),
            out device);

    public static UsbMscDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(
            alias,
            OsErrorDomain.Usb,
            &NativeUsbMsc.Open,
            &NativeUsbMsc.Close,
            static h => new UsbMscDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out UsbMscDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(
            descriptor,
            OsFamilyKind.UsbMsc,
            OsErrorDomain.Usb,
            &NativeUsbMsc.OpenDevice,
            &NativeUsbMsc.Close,
            static h => new UsbMscDevice(h),
            out device);

    public static UsbMscDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(
            descriptor,
            OsFamilyKind.UsbMsc,
            OsErrorDomain.Usb,
            &NativeUsbMsc.OpenDevice,
            &NativeUsbMsc.Close,
            static h => new UsbMscDevice(h));

    public OsResult TryAttachMediaAlias(string blockAlias, bool readOnly = false, bool optional = false)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Usb);
        }

        var state = new AttachMediaState(handle, readOnly ? (byte)1 : (byte)0);
        return Utf8PathHelper.WithNativeAlias(
            blockAlias,
            optional,
            OsErrorDomain.Usb,
            ref state,
            static (NativeAlias* nativeAlias, ref AttachMediaState s) =>
                NativeUsbMsc.AttachMedia(s.Handle, nativeAlias, s.ReadOnly));
    }

    public void AttachMediaAlias(string blockAlias, bool readOnly = false)
    {
        _ = GetHandleOrThrow();
        ArgumentNullException.ThrowIfNull(blockAlias);
        TryAttachMediaAlias(blockAlias, readOnly, optional: false)
            .ThrowIfFailed($"UsbMscDevice.AttachMediaAlias({blockAlias})");
    }

    public OsResult TryAttachMedia(string blockPath, bool readOnly = false)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Usb);
        }

        var state = new AttachMediaState(handle, readOnly ? (byte)1 : (byte)0);
        return Utf8PathHelper.TryWithDevicePath(
            blockPath,
            OsErrorDomain.Usb,
            ref state,
            static (byte* pathPtr, ref AttachMediaState s) =>
                NativeUsbMsc.AttachMediaPath(s.Handle, pathPtr, s.ReadOnly));
    }

    public void AttachMedia(string blockPath, bool readOnly = false)
    {
        _ = GetHandleOrThrow();
        ArgumentNullException.ThrowIfNull(blockPath);
        TryAttachMedia(blockPath, readOnly)
            .ThrowIfFailed($"UsbMscDevice.AttachMedia({blockPath})");
    }

    public OsResult TryDetachMedia(OsDeadline deadline)
        => TryInvokeWithDeadline(OsErrorDomain.Usb, &NativeUsbMsc.DetachMedia, deadline);

    public OsResult TryDetachMedia()
        => TryDetachMedia(OsDeadline.Infinite);

    public void DetachMedia(OsDeadline deadline)
        => InvokeWithDeadline(&NativeUsbMsc.DetachMedia, deadline, "UsbMscDevice.DetachMedia");

    public void DetachMedia()
        => DetachMedia(OsDeadline.Infinite);

    public OsResult TryPollStep(OsDeadline deadline)
        => TryInvokeWithDeadline(OsErrorDomain.Usb, &NativeUsbMsc.PollStep, deadline);

    public OsResult TryPollStep()
        => TryPollStep(OsDeadline.Infinite);

    public void PollStep(OsDeadline deadline)
        => InvokeWithDeadline(&NativeUsbMsc.PollStep, deadline, "UsbMscDevice.PollStep");

    public void PollStep()
        => PollStep(OsDeadline.Infinite);

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.Usb, &NativeUsbMsc.Abort);

    public void Abort()
        => AbortNative(&NativeUsbMsc.Abort, "UsbMscDevice.Abort");

    public OsResult TryStartService(UsbMscServiceConfig? config = null)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Usb);
        }

        if (config.HasValue)
        {
            UsbMscServiceConfig local = config.Value;
            return NativeUsbMsc.ServiceStart(handle, &local);
        }

        return NativeUsbMsc.ServiceStart(handle, null);
    }

    public void StartService(UsbMscServiceConfig? config = null)
    {
        _ = GetHandleOrThrow();
        TryStartService(config).ThrowIfFailed("UsbMscDevice.StartService");
    }

    public OsResult TryStopService(OsDeadline deadline)
        => TryInvokeWithDeadline(OsErrorDomain.Usb, &NativeUsbMsc.ServiceStop, deadline);

    public OsResult TryStopService()
        => TryStopService(OsDeadline.Infinite);

    public void StopService(OsDeadline deadline)
        => InvokeWithDeadline(&NativeUsbMsc.ServiceStop, deadline, "UsbMscDevice.StopService");

    public void StopService()
        => StopService(OsDeadline.Infinite);

    public OsResult TryGetInfo(out UsbMscInfo info)
    {
        info = default;
        OsResult res = TryQueryNative(OsErrorDomain.Usb, &NativeUsbMsc.GetInfo, out NativeUsbMscInfo raw);
        if (res.IsOk)
        {
            info = UsbMscInfo.FromNative(in raw);
        }

        return res;
    }

    public UsbMscInfo GetInfo()
    {
        NativeUsbMscInfo raw = QueryNative<NativeUsbMscInfo>(&NativeUsbMsc.GetInfo, "UsbMscDevice.GetInfo");
        return UsbMscInfo.FromNative(in raw);
    }

    public OsResult TryGetState(out UsbMscState state)
        => TryQueryNative(OsErrorDomain.Usb, &NativeUsbMsc.GetState, out state);

    public UsbMscState GetState()
        => QueryNative<UsbMscState>(&NativeUsbMsc.GetState, "UsbMscDevice.GetState");

    public OsResult TryWaitEvent(UsbMscEventMask eventMask, OsDeadline deadline, out UsbMscEventMask events)
    {
        events = UsbMscEventMask.None;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Usb);
        }

        uint raw = 0;
        OsResult res = NativeUsbMsc.WaitEvent(handle, (uint)eventMask, deadline, &raw);
        if (res.IsOk)
        {
            events = (UsbMscEventMask)raw;
        }

        return res;
    }

    public OsResult TryWaitEvent(UsbMscEventMask eventMask, out UsbMscEventMask events)
        => TryWaitEvent(eventMask, OsDeadline.Infinite, out events);

    public UsbMscEventMask WaitEvent(UsbMscEventMask eventMask, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryWaitEvent(eventMask, deadline, out UsbMscEventMask events).ThrowIfFailed("UsbMscDevice.WaitEvent");
        return events;
    }

    public UsbMscEventMask WaitEvent(UsbMscEventMask eventMask)
        => WaitEvent(eventMask, OsDeadline.Infinite);

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeUsbMsc.Close(handle, deadline);

    private readonly struct AttachMediaState(uint handle, byte readOnly)
    {
        public readonly uint Handle = handle;
        public readonly byte ReadOnly = readOnly;
    }
}
