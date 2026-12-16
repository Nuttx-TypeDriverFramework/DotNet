using System.Runtime.InteropServices;

namespace NuttX.Typed.Interop;

/// <summary>
/// Blittable mirror of C <c>os_display_layer_cfg</c> (32 B on ILP32, 40 B on LP64/LLP64).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NativeDisplayLayerCfg
{
    public nint Surface;
    public nint DirtyRects;
    public OsRect Dst;
    public uint DirtyCount;
    public uint ColorKeyRgb888;
    public uint Blend;
    public byte LayerIndex;
    public byte Opacity;
    public byte ColorKeyEnable;
}

/// <summary>
/// Blittable mirror of C <c>os_gfx2d_cmd_fill</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NativeGfx2dCmdFill
{
    public uint ColorArgb8888;
}

/// <summary>
/// Blittable mirror of C <c>os_gfx2d_cmd_fill_blend</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NativeGfx2dCmdFillBlend
{
    public nint Bg;
    public uint ColorArgb8888;
    public ushort BgX;
    public ushort BgY;
}

/// <summary>
/// Blittable mirror of C <c>os_gfx2d_cmd_blit</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NativeGfx2dCmdBlit
{
    public nint Src;
    public ushort SrcX;
    public ushort SrcY;
    public uint AlphaMode;
    public byte Alpha;
}

/// <summary>
/// Blittable mirror of C <c>os_gfx2d_cmd_blend</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NativeGfx2dCmdBlend
{
    public nint Fg;
    public nint Bg;
    public ushort FgX;
    public ushort FgY;
    public ushort BgX;
    public ushort BgY;
    public uint FgAlphaMode;
    public byte FgAlpha;
}

/// <summary>
/// Blittable mirror of C <c>os_gfx2d_cmd_blend_bg</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NativeGfx2dCmdBlendBg
{
    public nint Fg;
    public uint BgColorArgb8888;
    public ushort FgX;
    public ushort FgY;
    public uint FgAlphaMode;
    public byte FgAlpha;
}

/// <summary>
/// Blittable mirror of C <c>os_gfx2d_cmd_mask_blend</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NativeGfx2dCmdMaskBlend
{
    public nint Mask;
    public nint Bg;
    public uint ColorArgb8888;
    public ushort MaskX;
    public ushort MaskY;
    public ushort BgX;
    public ushort BgY;
}

/// <summary>
/// Cross-32/64-bit union mirroring the anonymous <c>u</c> member of C <c>os_gfx2d_cmd</c>.
/// All six variants start at offset 0 with zero hardcoded non-zero field offsets.
/// </summary>
[StructLayout(LayoutKind.Explicit)]
internal struct NativeGfx2dCmdUnion
{
    [FieldOffset(0)]
    public NativeGfx2dCmdFill Fill;

    [FieldOffset(0)]
    public NativeGfx2dCmdFillBlend FillBlend;

    [FieldOffset(0)]
    public NativeGfx2dCmdBlit Blit;

    [FieldOffset(0)]
    public NativeGfx2dCmdBlend Blend;

    [FieldOffset(0)]
    public NativeGfx2dCmdBlendBg BlendBg;

    [FieldOffset(0)]
    public NativeGfx2dCmdMaskBlend MaskBlend;
}

/// <summary>
/// Blittable mirror of C <c>os_gfx2d_cmd</c> (40 B on 32-bit, 56 B on 64-bit).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NativeGfx2dCmd
{
    public uint Op;
    public nint Dst;
    public OsRect Rect;
    public NativeGfx2dCmdUnion Union;
}

/// <summary>
/// Blittable mirror of C <c>os_usb_msc_info</c> (48 B).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct NativeUsbMscInfo
{
    public uint IoBufBytes;
    public uint BotBufBytes;
    public ushort MaxPacketSize;
    public byte InterfaceNumber;
    public byte InEndpoint;
    public byte OutEndpoint;
    public byte LunCount;
    public fixed byte Vendor[9];
    public fixed byte Product[17];
    public fixed byte Revision[5];
}

/// <summary>
/// Blittable mirror of C <c>os_usb_net_info</c> (32 B).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct NativeUsbNetInfo
{
    public fixed byte IfName[16];
    public fixed byte Mac[6];
    public ushort Mtu;
    public uint NtbInMaxBytes;
    public uint NtbOutMaxBytes;
}

internal static unsafe partial class NativeDisplay
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_display_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_display_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_display_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_display_close")]
    internal static partial OsResult Close(uint disp, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_display_abort")]
    internal static partial OsResult Abort(uint disp);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_display_get_info")]
    internal static partial OsResult GetInfo(uint disp, DisplayInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_display_get_state")]
    internal static partial OsResult GetState(uint disp, DisplayState* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_display_set_power")]
    internal static partial OsResult SetPower(uint disp, uint state, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_display_set_brightness")]
    internal static partial OsResult SetBrightness(uint disp, uint brightnessPpm);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_display_fb_alloc")]
    internal static partial OsResult FbAlloc(uint disp, OsSurfaceSpec* spec, nint outFb);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_display_fb_free")]
    internal static partial OsResult FbFree(uint disp, nint fb);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_display_fb_wrap")]
    internal static partial OsResult FbWrap(
        uint disp,
        byte* cpuAddr,
        uint sizeBytes,
        uint strideBytes,
        OsSurfaceSpec* spec,
        nint outFb);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_display_fb_in_use")]
    internal static partial byte FbInUse(uint disp, nint fb);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_display_commit")]
    internal static partial OsResult Commit(
        uint disp,
        NativeDisplayLayerCfg* layers,
        uint layerCount,
        uint mode,
        OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_display_present")]
    internal static partial OsResult Present(
        uint disp,
        nint fb,
        OsRect* dirtyRects,
        uint dirtyCount,
        uint mode,
        OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_display_wait_vsync")]
    internal static partial OsResult WaitVsync(uint disp, ulong* outVsyncSeq, OsDeadline deadline);
}

internal static unsafe partial class NativeGfx2d
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_gfx2d_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_gfx2d_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_gfx2d_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_gfx2d_close")]
    internal static partial OsResult Close(uint gfx, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_gfx2d_abort")]
    internal static partial OsResult Abort(uint gfx);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_gfx2d_get_info")]
    internal static partial OsResult GetInfo(uint gfx, Gfx2dInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_gfx2d_get_state")]
    internal static partial OsResult GetState(uint gfx, Gfx2dState* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_gfx2d_surface_alloc")]
    internal static partial OsResult SurfaceAlloc(
        uint gfx,
        OsSurfaceSpec* spec,
        uint policy,
        nint outSurf);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_gfx2d_surface_wrap")]
    internal static partial OsResult SurfaceWrap(
        uint gfx,
        byte* cpuAddr,
        uint sizeBytes,
        uint strideBytes,
        OsSurfaceSpec* spec,
        nint outSurf);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_gfx2d_submit_batch")]
    internal static partial OsResult SubmitBatch(
        uint gfx,
        NativeGfx2dCmd* cmds,
        uint count,
        uint* outCompleted,
        OsDeadline deadline);
}

internal static unsafe partial class NativeJpeg
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_jpeg_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_jpeg_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_jpeg_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_jpeg_close")]
    internal static partial OsResult Close(uint jpeg, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_jpeg_abort")]
    internal static partial OsResult Abort(uint jpeg);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_jpeg_get_info")]
    internal static partial OsResult GetInfo(uint jpeg, JpegInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_jpeg_get_state")]
    internal static partial OsResult GetState(uint jpeg, JpegState* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_jpeg_surface_alloc")]
    internal static partial OsResult SurfaceAlloc(
        uint jpeg,
        OsSurfaceSpec* spec,
        uint policy,
        nint outSurf);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_jpeg_surface_wrap")]
    internal static partial OsResult SurfaceWrap(
        uint jpeg,
        byte* cpuAddr,
        uint sizeBytes,
        uint strideBytes,
        OsSurfaceSpec* spec,
        nint outSurf);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_jpeg_probe")]
    internal static partial OsResult Probe(
        uint jpeg,
        byte* src,
        nuint srcLen,
        JpegImageInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_jpeg_decode")]
    internal static partial OsResult Decode(
        uint jpeg,
        byte* src,
        nuint srcLen,
        nint dst,
        JpegDecodeOptions* opts,
        OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_jpeg_encode")]
    internal static partial OsResult Encode(
        uint jpeg,
        nint src,
        byte* dst,
        nuint dstCap,
        nuint* outLen,
        JpegEncodeOptions* opts,
        OsDeadline deadline);
}

internal static unsafe partial class NativeInput
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_input_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_input_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_input_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_input_close")]
    internal static partial OsResult Close(uint input, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_input_abort")]
    internal static partial OsResult Abort(uint input);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_input_read")]
    internal static partial OsResult Read(
        uint input,
        InputEvent* events,
        uint capacity,
        uint* outCount,
        OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_input_get_touch_state")]
    internal static partial OsResult GetTouchState(uint input, InputTouchSnapshot* outSnap);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_input_flush")]
    internal static partial OsResult Flush(uint input);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_input_get_info")]
    internal static partial OsResult GetInfo(uint input, InputInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_input_get_state")]
    internal static partial OsResult GetState(uint input, InputState* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_input_get_transform")]
    internal static partial OsResult GetTransform(uint input, InputTransform* outTransform);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_input_set_transform")]
    internal static partial OsResult SetTransform(uint input, InputTransform* transform);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_input_set_power")]
    internal static partial OsResult SetPower(uint input, uint state);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_input_hw_reset")]
    internal static partial OsResult HwReset(uint input);
}

internal static unsafe partial class NativeUsbDev
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_dev_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_dev_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_dev_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_dev_close")]
    internal static partial OsResult Close(uint dev, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_dev_get_info")]
    internal static partial OsResult GetInfo(uint dev, UsbDeviceInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_dev_connect")]
    internal static partial OsResult Connect(uint dev);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_dev_disconnect")]
    internal static partial OsResult Disconnect(uint dev);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_dev_set_serial_string")]
    internal static partial OsResult SetSerialString(uint dev, byte* asciiSerial);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_dev_get_state")]
    internal static partial OsResult GetState(NativeAlias* alias, UsbDeviceStateInfo* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_dev_get_state_path")]
    internal static partial OsResult GetStatePath(byte* path, UsbDeviceStateInfo* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_dev_get_state_device")]
    internal static partial OsResult GetStateDevice(nint dev, UsbDeviceStateInfo* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_dev_wait_event")]
    internal static partial OsResult WaitEvent(
        NativeAlias* alias,
        uint eventMask,
        uint* inoutSeq,
        OsDeadline deadline,
        uint* outEvents);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_dev_wait_event_path")]
    internal static partial OsResult WaitEventPath(
        byte* path,
        uint eventMask,
        uint* inoutSeq,
        OsDeadline deadline,
        uint* outEvents);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_dev_wait_event_device")]
    internal static partial OsResult WaitEventDevice(
        nint dev,
        uint eventMask,
        uint* inoutSeq,
        OsDeadline deadline,
        uint* outEvents);
}

internal static unsafe partial class NativeUsbSerial
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_serial_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_serial_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_serial_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_serial_close")]
    internal static partial OsResult Close(uint ser, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_serial_read")]
    internal static partial OsResult Read(
        uint ser,
        byte* buf,
        uint cap,
        OsDeadline deadline,
        uint* outRead);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_serial_write")]
    internal static partial OsResult Write(
        uint ser,
        byte* buf,
        uint len,
        OsDeadline deadline,
        uint* outWritten);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_serial_drain")]
    internal static partial OsResult Drain(uint ser, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_serial_abort")]
    internal static partial OsResult Abort(uint ser);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_serial_get_info")]
    internal static partial OsResult GetInfo(uint ser, UsbSerialInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_serial_get_state")]
    internal static partial OsResult GetState(uint ser, UsbSerialState* outState);
}

internal static unsafe partial class NativeUsbBulk
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_bulk_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_bulk_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_bulk_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_bulk_close")]
    internal static partial OsResult Close(uint bulk, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_bulk_send_packet")]
    internal static partial OsResult SendPacket(
        uint bulk,
        byte* buf,
        uint len,
        uint flags,
        OsDeadline deadline,
        uint* outSent);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_bulk_recv_packet")]
    internal static partial OsResult RecvPacket(
        uint bulk,
        byte* buf,
        uint cap,
        OsDeadline deadline,
        uint* outLen);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_bulk_abort")]
    internal static partial OsResult Abort(uint bulk);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_bulk_get_info")]
    internal static partial OsResult GetInfo(uint bulk, UsbBulkInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_bulk_get_state")]
    internal static partial OsResult GetState(uint bulk, UsbBulkState* outState);
}

internal static unsafe partial class NativeUsbMsc
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_msc_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_msc_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_msc_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_msc_close")]
    internal static partial OsResult Close(uint msc, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_msc_attach_media")]
    internal static partial OsResult AttachMedia(uint msc, NativeAlias* blockAlias, byte readOnly);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_msc_attach_media_path")]
    internal static partial OsResult AttachMediaPath(uint msc, byte* blockPath, byte readOnly);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_msc_detach_media")]
    internal static partial OsResult DetachMedia(uint msc, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_msc_poll_step")]
    internal static partial OsResult PollStep(uint msc, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_msc_abort")]
    internal static partial OsResult Abort(uint msc);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_msc_service_start")]
    internal static partial OsResult ServiceStart(uint msc, UsbMscServiceConfig* cfg);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_msc_service_stop")]
    internal static partial OsResult ServiceStop(uint msc, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_msc_get_info")]
    internal static partial OsResult GetInfo(uint msc, NativeUsbMscInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_msc_get_state")]
    internal static partial OsResult GetState(uint msc, UsbMscState* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_msc_wait_event")]
    internal static partial OsResult WaitEvent(
        uint msc,
        uint eventMask,
        OsDeadline deadline,
        uint* outEvents);
}

internal static unsafe partial class NativeUsbNet
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_net_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_net_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_net_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_net_close")]
    internal static partial OsResult Close(uint net, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_net_get_info")]
    internal static partial OsResult GetInfo(uint net, NativeUsbNetInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_usb_net_get_state")]
    internal static partial OsResult GetState(uint net, UsbNetState* outState);
}
