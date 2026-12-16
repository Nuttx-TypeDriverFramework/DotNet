using System.Runtime.InteropServices;

namespace NuttX.Typed.Interop;

/// <summary>
/// Stable ABI discriminator matching <c>os_dotnet_waitset_adapter_kind</c> in <c>abi_bridge.h</c>.
/// </summary>
internal enum WaitsetAdapterKind : uint
{
    Uart = 1,
    Can = 2,
    AdcStream = 3,
    Input = 4,
    UsbSerial = 5,
    UsbBulk = 6,
    Rtc = 7,
    Gpio = 8,
    Timer = 9,
    Wdt = 10,
    Dac = 11,
    Display = 12,
    Eth = 13,
    UsbNet = 14,
    UsbMsc = 15,
    UsbDevWatch = 16,
    Block = 17,
    BlockWatch = 18
}

internal static unsafe partial class NativeWaitset
{
    /* ===== 11 Core C waitset.h symbols ===== */

    [LibraryImport(NativeLib.Name, EntryPoint = "os_waitset_init")]
    internal static partial OsResult Init(nint ws);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_waitset_destroy")]
    internal static partial OsResult Destroy(nint ws);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_waitset_attach")]
    internal static partial OsResult Attach(
        nint ws,
        nint entry,
        uint sourceKind,
        ulong userKey,
        uint flags);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_waitset_detach")]
    internal static partial OsResult Detach(nint entry);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_waitset_signal")]
    internal static partial OsResult Signal(nint entry, uint events);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_waitset_rearm")]
    internal static partial OsResult Rearm(nint entry);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_waitset_wait")]
    internal static partial OsResult Wait(
        nint ws,
        WaitsetEvent* outEvents,
        uint maxEvents,
        uint* outCount,
        OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_waitset_wake")]
    internal static partial OsResult Wake(nint ws);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_waitset_abort")]
    internal static partial OsResult Abort(nint ws);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_waitset_reset_abort")]
    internal static partial OsResult ResetAbort(nint ws);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_waitset_get_state")]
    internal static partial OsResult GetState(nint ws, WaitsetState* outState);

    /* ===== Runtime ABI size queries (abi_bridge.c) ===== */

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_sizes")]
    internal static partial void GetSizes(uint* outWsBytes, uint* outEntryBytes);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_adapter_size")]
    internal static partial uint GetAdapterSize(uint adapterKind);

    /* ===== 18 Waitset adapter thin exports (abi_bridge.c) ===== */

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_uart_bind")]
    internal static partial OsResult BindUart(nint ws, nint adapter, uint handle, uint eventMask, ulong userKey, uint flags);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_uart_unbind")]
    internal static partial OsResult UnbindUart(nint adapter);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_can_bind")]
    internal static partial OsResult BindCan(nint ws, nint adapter, uint handle, uint eventMask, ulong userKey, uint flags);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_can_unbind")]
    internal static partial OsResult UnbindCan(nint adapter);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_adc_stream_bind")]
    internal static partial OsResult BindAdcStream(nint ws, nint adapter, uint handle, uint eventMask, ulong userKey, uint flags);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_adc_stream_unbind")]
    internal static partial OsResult UnbindAdcStream(nint adapter);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_input_bind")]
    internal static partial OsResult BindInput(nint ws, nint adapter, uint handle, uint eventMask, ulong userKey, uint flags);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_input_unbind")]
    internal static partial OsResult UnbindInput(nint adapter);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_usb_serial_bind")]
    internal static partial OsResult BindUsbSerial(nint ws, nint adapter, uint handle, uint eventMask, ulong userKey, uint flags);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_usb_serial_unbind")]
    internal static partial OsResult UnbindUsbSerial(nint adapter);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_usb_bulk_bind")]
    internal static partial OsResult BindUsbBulk(nint ws, nint adapter, uint handle, uint eventMask, ulong userKey, uint flags);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_usb_bulk_unbind")]
    internal static partial OsResult UnbindUsbBulk(nint adapter);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_rtc_bind")]
    internal static partial OsResult BindRtc(nint ws, nint adapter, uint handle, uint eventMask, ulong userKey, uint flags);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_rtc_unbind")]
    internal static partial OsResult UnbindRtc(nint adapter);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_gpio_bind")]
    internal static partial OsResult BindGpio(nint ws, nint adapter, uint handle, uint eventMask, ulong userKey, uint flags);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_gpio_unbind")]
    internal static partial OsResult UnbindGpio(nint adapter);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_timer_bind")]
    internal static partial OsResult BindTimer(nint ws, nint adapter, uint handle, uint eventMask, ulong userKey, uint flags);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_timer_unbind")]
    internal static partial OsResult UnbindTimer(nint adapter);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_wdt_bind")]
    internal static partial OsResult BindWdt(nint ws, nint adapter, uint handle, ulong userKey, uint flags);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_wdt_unbind")]
    internal static partial OsResult UnbindWdt(nint adapter);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_dac_bind")]
    internal static partial OsResult BindDac(nint ws, nint adapter, uint handle, uint eventMask, ulong userKey, uint flags);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_dac_unbind")]
    internal static partial OsResult UnbindDac(nint adapter);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_display_bind")]
    internal static partial OsResult BindDisplay(nint ws, nint adapter, uint handle, uint eventMask, ulong userKey, uint flags);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_display_unbind")]
    internal static partial OsResult UnbindDisplay(nint adapter);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_eth_bind")]
    internal static partial OsResult BindEth(nint ws, nint adapter, uint handle, uint eventMask, ulong userKey, uint flags);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_eth_unbind")]
    internal static partial OsResult UnbindEth(nint adapter);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_usb_net_bind")]
    internal static partial OsResult BindUsbNet(nint ws, nint adapter, uint handle, uint eventMask, ulong userKey, uint flags);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_usb_net_unbind")]
    internal static partial OsResult UnbindUsbNet(nint adapter);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_usb_msc_bind")]
    internal static partial OsResult BindUsbMsc(nint ws, nint adapter, uint handle, uint eventMask, ulong userKey, uint flags);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_usb_msc_unbind")]
    internal static partial OsResult UnbindUsbMsc(nint adapter);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_usb_dev_watch_bind_device")]
    internal static partial OsResult BindUsbDevWatchDevice(
        nint ws,
        nint adapter,
        nint dev,
        uint eventMask,
        ulong userKey,
        uint flags,
        nint outInitial);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_usb_dev_watch_bind_path")]
    internal static partial OsResult BindUsbDevWatchPath(
        nint ws,
        nint adapter,
        byte* path,
        uint eventMask,
        ulong userKey,
        uint flags,
        nint outInitial);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_usb_dev_watch_unbind")]
    internal static partial OsResult UnbindUsbDevWatch(nint adapter);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_block_bind")]
    internal static partial OsResult BindBlock(nint ws, nint adapter, uint handle, uint eventMask, ulong userKey, uint flags);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_block_unbind")]
    internal static partial OsResult UnbindBlock(nint adapter);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_block_watch_bind_device")]
    internal static partial OsResult BindBlockWatchDevice(
        nint ws,
        nint adapter,
        nint dev,
        uint eventMask,
        ulong userKey,
        uint flags,
        nint outInitial);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_block_watch_bind_path")]
    internal static partial OsResult BindBlockWatchPath(
        nint ws,
        nint adapter,
        byte* path,
        uint eventMask,
        ulong userKey,
        uint flags,
        nint outInitial);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_waitset_block_watch_unbind")]
    internal static partial OsResult UnbindBlockWatch(nint adapter);
}
