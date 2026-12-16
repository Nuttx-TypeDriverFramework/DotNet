using NuttX.Typed.Interop;

namespace NuttX.Typed;

public sealed unsafe partial class OsWaitset
{
    public OsResult TryBind(
        GpioDevice device,
        GpioEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindDevice(
            device,
            WaitsetAdapterKind.Gpio,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindGpio,
            &NativeWaitset.UnbindGpio,
            out binding);

    public WaitsetBinding Bind(
        GpioDevice device,
        GpioEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindDevice(
            device,
            WaitsetAdapterKind.Gpio,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindGpio,
            &NativeWaitset.UnbindGpio);

    public OsResult TryBind(
        UartDevice device,
        UartEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindDevice(
            device,
            WaitsetAdapterKind.Uart,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindUart,
            &NativeWaitset.UnbindUart,
            out binding);

    public WaitsetBinding Bind(
        UartDevice device,
        UartEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindDevice(
            device,
            WaitsetAdapterKind.Uart,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindUart,
            &NativeWaitset.UnbindUart);

    public OsResult TryBind(
        CanDevice device,
        CanEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindDevice(
            device,
            WaitsetAdapterKind.Can,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindCan,
            &NativeWaitset.UnbindCan,
            out binding);

    public WaitsetBinding Bind(
        CanDevice device,
        CanEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindDevice(
            device,
            WaitsetAdapterKind.Can,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindCan,
            &NativeWaitset.UnbindCan);

    public OsResult TryBind(
        AdcStreamDevice device,
        AdcStreamEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindDevice(
            device,
            WaitsetAdapterKind.AdcStream,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindAdcStream,
            &NativeWaitset.UnbindAdcStream,
            out binding);

    public WaitsetBinding Bind(
        AdcStreamDevice device,
        AdcStreamEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindDevice(
            device,
            WaitsetAdapterKind.AdcStream,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindAdcStream,
            &NativeWaitset.UnbindAdcStream);

    public OsResult TryBind(
        DacDevice device,
        DacEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindDevice(
            device,
            WaitsetAdapterKind.Dac,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindDac,
            &NativeWaitset.UnbindDac,
            out binding);

    public WaitsetBinding Bind(
        DacDevice device,
        DacEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindDevice(
            device,
            WaitsetAdapterKind.Dac,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindDac,
            &NativeWaitset.UnbindDac);
}
