using NuttX.Typed.Interop;

namespace NuttX.Typed;

public sealed unsafe partial class OsWaitset
{
    public OsResult TryBind(
        TimerDevice device,
        TimerEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindDevice(
            device,
            WaitsetAdapterKind.Timer,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindTimer,
            &NativeWaitset.UnbindTimer,
            out binding);

    public WaitsetBinding Bind(
        TimerDevice device,
        TimerEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindDevice(
            device,
            WaitsetAdapterKind.Timer,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindTimer,
            &NativeWaitset.UnbindTimer);

    public OsResult TryBind(
        RtcDevice device,
        RtcEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindDevice(
            device,
            WaitsetAdapterKind.Rtc,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindRtc,
            &NativeWaitset.UnbindRtc,
            out binding);

    public WaitsetBinding Bind(
        RtcDevice device,
        RtcEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindDevice(
            device,
            WaitsetAdapterKind.Rtc,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindRtc,
            &NativeWaitset.UnbindRtc);

    public OsResult TryBind(
        WdtDevice device,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindDeviceNoMask(
            device,
            WaitsetAdapterKind.Wdt,
            userKey,
            flags,
            &NativeWaitset.BindWdt,
            &NativeWaitset.UnbindWdt,
            out binding);

    public WaitsetBinding Bind(
        WdtDevice device,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindDeviceNoMask(
            device,
            WaitsetAdapterKind.Wdt,
            userKey,
            flags,
            &NativeWaitset.BindWdt,
            &NativeWaitset.UnbindWdt);

    public OsResult TryBind(
        BlockDevice device,
        BlockEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindDevice(
            device,
            WaitsetAdapterKind.Block,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindBlock,
            &NativeWaitset.UnbindBlock,
            out binding);

    public WaitsetBinding Bind(
        BlockDevice device,
        BlockEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindDevice(
            device,
            WaitsetAdapterKind.Block,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindBlock,
            &NativeWaitset.UnbindBlock);

    public OsResult TryBindBlockWatch(
        string path,
        BlockEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        out BlockMediaState initialState,
        WaitsetFlags flags = WaitsetFlags.None)
        => ConvertBlockMediaState(
            TryBindWatchPath(
                path,
                WaitsetAdapterKind.BlockWatch,
                (uint)eventMask,
                userKey,
                flags,
                &NativeWaitset.BindBlockWatchPath,
                &NativeWaitset.UnbindBlockWatch,
                out binding,
                out NativeBlockMediaState rawInitial),
            in rawInitial,
            out initialState);

    public OsResult TryBindBlockWatch(
        string path,
        BlockEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindBlockWatch(path, eventMask, userKey, out binding, out _, flags);

    public WaitsetBinding BindBlockWatch(
        string path,
        BlockEventMask eventMask,
        ulong userKey,
        out BlockMediaState initialState,
        WaitsetFlags flags = WaitsetFlags.None)
        => ConvertBlockMediaState(
            BindWatchPath(
                path,
                WaitsetAdapterKind.BlockWatch,
                (uint)eventMask,
                userKey,
                flags,
                &NativeWaitset.BindBlockWatchPath,
                &NativeWaitset.UnbindBlockWatch,
                out NativeBlockMediaState rawInitial),
            in rawInitial,
            out initialState);

    public WaitsetBinding BindBlockWatch(
        string path,
        BlockEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindBlockWatch(path, eventMask, userKey, out _, flags);

    public OsResult TryBindBlockWatchAlias(
        string alias,
        BlockEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        out BlockMediaState initialState,
        WaitsetFlags flags = WaitsetFlags.None,
        bool optional = false)
        => ConvertBlockMediaState(
            TryBindWatchAlias(
                alias,
                optional,
                WaitsetAdapterKind.BlockWatch,
                (uint)eventMask,
                userKey,
                flags,
                &NativeWaitset.BindBlockWatchDevice,
                &NativeWaitset.UnbindBlockWatch,
                out binding,
                out NativeBlockMediaState rawInitial),
            in rawInitial,
            out initialState);

    public OsResult TryBindBlockWatchAlias(
        string alias,
        BlockEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None,
        bool optional = false)
        => TryBindBlockWatchAlias(alias, eventMask, userKey, out binding, out _, flags, optional);

    public WaitsetBinding BindBlockWatchAlias(
        string alias,
        BlockEventMask eventMask,
        ulong userKey,
        out BlockMediaState initialState,
        WaitsetFlags flags = WaitsetFlags.None)
        => ConvertBlockMediaState(
            BindWatchAlias(
                alias,
                WaitsetAdapterKind.BlockWatch,
                (uint)eventMask,
                userKey,
                flags,
                &NativeWaitset.BindBlockWatchDevice,
                &NativeWaitset.UnbindBlockWatch,
                out NativeBlockMediaState rawInitial),
            in rawInitial,
            out initialState);

    public WaitsetBinding BindBlockWatchAlias(
        string alias,
        BlockEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindBlockWatchAlias(alias, eventMask, userKey, out _, flags);

    public OsResult TryBindBlockWatch(
        DeviceDescriptor descriptor,
        BlockEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        out BlockMediaState initialState,
        WaitsetFlags flags = WaitsetFlags.None)
        => ConvertBlockMediaState(
            TryBindWatchDescriptor(
                descriptor,
                WaitsetAdapterKind.BlockWatch,
                (uint)eventMask,
                userKey,
                flags,
                &NativeWaitset.BindBlockWatchDevice,
                &NativeWaitset.UnbindBlockWatch,
                out binding,
                out NativeBlockMediaState rawInitial),
            in rawInitial,
            out initialState);

    public OsResult TryBindBlockWatch(
        DeviceDescriptor descriptor,
        BlockEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindBlockWatch(descriptor, eventMask, userKey, out binding, out _, flags);

    public WaitsetBinding BindBlockWatch(
        DeviceDescriptor descriptor,
        BlockEventMask eventMask,
        ulong userKey,
        out BlockMediaState initialState,
        WaitsetFlags flags = WaitsetFlags.None)
        => ConvertBlockMediaState(
            BindWatchDescriptor(
                descriptor,
                WaitsetAdapterKind.BlockWatch,
                (uint)eventMask,
                userKey,
                flags,
                &NativeWaitset.BindBlockWatchDevice,
                &NativeWaitset.UnbindBlockWatch,
                out NativeBlockMediaState rawInitial),
            in rawInitial,
            out initialState);

    public WaitsetBinding BindBlockWatch(
        DeviceDescriptor descriptor,
        BlockEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindBlockWatch(descriptor, eventMask, userKey, out _, flags);

    public OsResult TryBind(
        EthDevice device,
        EthEventMask eventMask,
        ulong userKey,
        out WaitsetBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryBindDevice(
            device,
            WaitsetAdapterKind.Eth,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindEth,
            &NativeWaitset.UnbindEth,
            out binding);

    public WaitsetBinding Bind(
        EthDevice device,
        EthEventMask eventMask,
        ulong userKey,
        WaitsetFlags flags = WaitsetFlags.None)
        => BindDevice(
            device,
            WaitsetAdapterKind.Eth,
            (uint)eventMask,
            userKey,
            flags,
            &NativeWaitset.BindEth,
            &NativeWaitset.UnbindEth);

    private static OsResult ConvertBlockMediaState(
        OsResult res,
        in NativeBlockMediaState rawInitial,
        out BlockMediaState initialState)
    {
        initialState = res.IsOk ? BlockMediaState.FromNative(in rawInitial) : default;
        return res;
    }

    private static WaitsetBinding ConvertBlockMediaState(
        WaitsetBinding binding,
        in NativeBlockMediaState rawInitial,
        out BlockMediaState initialState)
    {
        initialState = BlockMediaState.FromNative(in rawInitial);
        return binding;
    }
}
