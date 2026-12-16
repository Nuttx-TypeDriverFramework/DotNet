using NuttX.Typed.Interop;

namespace NuttX.Typed;

public sealed unsafe partial class OsWaitset
{
    public OsResult TryBind(
        DisplayDevice device,
        DisplayEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindDevice(
            device,
            WaitsetAdapterKind.Display,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindDisplay,
            &NativeWaitset.UnbindDisplay,
            out binding);

    public WaitsetBinding Bind(
        DisplayDevice device,
        DisplayEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindDevice(
            device,
            WaitsetAdapterKind.Display,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindDisplay,
            &NativeWaitset.UnbindDisplay);

    public OsResult TryBind(
        InputDevice device,
        InputEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindDevice(
            device,
            WaitsetAdapterKind.Input,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindInput,
            &NativeWaitset.UnbindInput,
            out binding);

    public WaitsetBinding Bind(
        InputDevice device,
        InputEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindDevice(
            device,
            WaitsetAdapterKind.Input,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindInput,
            &NativeWaitset.UnbindInput);

    public OsResult TryBind(
        UsbSerialDevice device,
        UsbSerialEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindDevice(
            device,
            WaitsetAdapterKind.UsbSerial,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindUsbSerial,
            &NativeWaitset.UnbindUsbSerial,
            out binding);

    public WaitsetBinding Bind(
        UsbSerialDevice device,
        UsbSerialEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindDevice(
            device,
            WaitsetAdapterKind.UsbSerial,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindUsbSerial,
            &NativeWaitset.UnbindUsbSerial);

    public OsResult TryBind(
        UsbBulkDevice device,
        UsbBulkEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindDevice(
            device,
            WaitsetAdapterKind.UsbBulk,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindUsbBulk,
            &NativeWaitset.UnbindUsbBulk,
            out binding);

    public WaitsetBinding Bind(
        UsbBulkDevice device,
        UsbBulkEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindDevice(
            device,
            WaitsetAdapterKind.UsbBulk,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindUsbBulk,
            &NativeWaitset.UnbindUsbBulk);

    public OsResult TryBind(
        UsbMscDevice device,
        UsbMscEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindDevice(
            device,
            WaitsetAdapterKind.UsbMsc,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindUsbMsc,
            &NativeWaitset.UnbindUsbMsc,
            out binding);

    public WaitsetBinding Bind(
        UsbMscDevice device,
        UsbMscEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindDevice(
            device,
            WaitsetAdapterKind.UsbMsc,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindUsbMsc,
            &NativeWaitset.UnbindUsbMsc);

    public OsResult TryBind(
        UsbNetDevice device,
        UsbNetEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindDevice(
            device,
            WaitsetAdapterKind.UsbNet,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindUsbNet,
            &NativeWaitset.UnbindUsbNet,
            out binding);

    public WaitsetBinding Bind(
        UsbNetDevice device,
        UsbNetEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindDevice(
            device,
            WaitsetAdapterKind.UsbNet,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindUsbNet,
            &NativeWaitset.UnbindUsbNet);

    public OsResult TryBindUsbDeviceWatch(
        string path,
        UsbDeviceEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        out UsbDeviceStateInfo initialState,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindWatchPath(
            path,
            WaitsetAdapterKind.UsbDevWatch,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindUsbDevWatchPath,
            &NativeWaitset.UnbindUsbDevWatch,
            out binding,
            out initialState);

    public OsResult TryBindUsbDeviceWatch(
        string path,
        UsbDeviceEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindUsbDeviceWatch(path, eventMask, userKey, out binding, out _, flags);

    public WaitsetBinding BindUsbDeviceWatch(
        string path,
        UsbDeviceEventMask eventMask,
        ulong userKey,
        out UsbDeviceStateInfo initialState,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindWatchPath(
            path,
            WaitsetAdapterKind.UsbDevWatch,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindUsbDevWatchPath,
            &NativeWaitset.UnbindUsbDevWatch,
            out initialState);

    public WaitsetBinding BindUsbDeviceWatch(
        string path,
        UsbDeviceEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindUsbDeviceWatch(path, eventMask, userKey, out _, flags);

    public OsResult TryBindUsbDeviceWatchAlias(
        string alias,
        UsbDeviceEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        out UsbDeviceStateInfo initialState,
        WaitsetFlags flags = WaitsetFlags.None,
        bool optional = false)
        => TryBindWatchAlias(
            alias,
            optional,
            WaitsetAdapterKind.UsbDevWatch,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindUsbDevWatchDevice,
            &NativeWaitset.UnbindUsbDevWatch,
            out binding,
            out initialState);

    public OsResult TryBindUsbDeviceWatchAlias(
        string alias,
        UsbDeviceEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None,
        bool optional = false)
        => TryBindUsbDeviceWatchAlias(alias, eventMask, userKey, out binding, out _, flags, optional);

    public WaitsetBinding BindUsbDeviceWatchAlias(
        string alias,
        UsbDeviceEventMask eventMask,
        ulong userKey,
        out UsbDeviceStateInfo initialState,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindWatchAlias(
            alias,
            WaitsetAdapterKind.UsbDevWatch,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindUsbDevWatchDevice,
            &NativeWaitset.UnbindUsbDevWatch,
            out initialState);

    public WaitsetBinding BindUsbDeviceWatchAlias(
        string alias,
        UsbDeviceEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindUsbDeviceWatchAlias(alias, eventMask, userKey, out _, flags);

    public OsResult TryBindUsbDeviceWatch(
        DeviceDescriptor descriptor,
        UsbDeviceEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        out UsbDeviceStateInfo initialState,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindWatchDescriptor(
            descriptor,
            WaitsetAdapterKind.UsbDevWatch,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindUsbDevWatchDevice,
            &NativeWaitset.UnbindUsbDevWatch,
            out binding,
            out initialState);

    public OsResult TryBindUsbDeviceWatch(
        DeviceDescriptor descriptor,
        UsbDeviceEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindUsbDeviceWatch(descriptor, eventMask, userKey, out binding, out _, flags);

    public WaitsetBinding BindUsbDeviceWatch(
        DeviceDescriptor descriptor,
        UsbDeviceEventMask eventMask,
        ulong userKey,
        out UsbDeviceStateInfo initialState,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindWatchDescriptor(
            descriptor,
            WaitsetAdapterKind.UsbDevWatch,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindUsbDevWatchDevice,
            &NativeWaitset.UnbindUsbDevWatch,
            out initialState);

    public WaitsetBinding BindUsbDeviceWatch(
        DeviceDescriptor descriptor,
        UsbDeviceEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindUsbDeviceWatch(descriptor, eventMask, userKey, out _, flags);
}
