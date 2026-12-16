using System.Runtime.InteropServices;

namespace NuttX.Typed.Interop;

/// <summary>
/// Exact 32-byte blittable streaming CRC context mirroring C <c>os_crc_stream</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NativeCrcStream
{
    public ulong Bytes;
    public CrcConfig Config;
    public uint State;
    public uint Magic;
}

/// <summary>
/// Blittable XIP mapping snapshot mirroring C <c>os_mtd_xip_view</c>
/// across 32-bit (24 B) and 64-bit (32 B) ABIs.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct NativeMtdXipView
{
    public byte* Base;
    public nuint BusAddr;
    public ulong SizeBytes;
    public byte Executable;
}

/// <summary>
/// Blittable block device geometry snapshot mirroring C <c>os_block_info</c> (48 B).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct NativeBlockInfo
{
    public ulong SectorCount;
    public uint SectorBytes;
    public uint OptimalIoSectors;
    public uint BusHz;
    public uint MediaGeneration;
    public uint Flags;
    public uint MediaKind;
    public byte BusWidth;
    public byte ManufacturerId;
    public fixed byte ProductName[8];
}

/// <summary>
/// Blittable media presence snapshot mirroring C <c>os_block_media_state</c>
/// across 32-bit (8 B) and 64-bit (16 B) ABIs.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NativeBlockMediaState
{
    public byte Present;
    public byte Removable;
    public byte VfsMounted;
    public nint VfsPath;
}

/// <summary>
/// Blittable automount slot snapshot mirroring C <c>os_block_automount_info</c>
/// across 32-bit (40 B) and 64-bit (56 B) ABIs.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NativeBlockAutomountInfo
{
    public nint DevPath;
    public nuint DevPathLen;
    public nint MountPoint;
    public nuint MountPointLen;
    public byte Running;
    public byte Present;
    public byte Mounted;
    public byte Suspended;
    public uint InsertCount;
    public uint RemoveCount;
    public uint MountOkCount;
    public uint MountFailCount;
    public int LastMountErrno;
}

/// <summary>
/// Blittable Ethernet static info snapshot mirroring C <c>os_eth_info</c> (32 B).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct NativeEthInfo
{
    public fixed byte IfName[16];
    public fixed byte Mac[6];
    public byte PhyAddr;
    public byte Rmii;
    public uint PhyId;
    public ushort Mtu;
    public byte TxDescCount;
    public byte RxDescCount;
}

internal static unsafe partial class NativeTimer
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_timer_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_timer_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_timer_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_timer_close")]
    internal static partial OsResult Close(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_timer_abort")]
    internal static partial OsResult Abort(uint handle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_timer_get_info")]
    internal static partial OsResult GetInfo(uint handle, TimerInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_timer_get_state")]
    internal static partial OsResult GetState(uint handle, TimerState* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_timer_start")]
    internal static partial OsResult Start(uint handle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_timer_stop")]
    internal static partial OsResult Stop(uint handle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_timer_get_counter")]
    internal static partial OsResult GetCounter(uint handle, ulong* outTicks, ulong* outNs);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_timer_start_periodic")]
    internal static partial OsResult StartPeriodic(uint handle, ulong periodNs);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_timer_start_oneshot")]
    internal static partial OsResult StartOneShot(uint handle, ulong delayNs);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_timer_set_period_ns")]
    internal static partial OsResult SetPeriodNs(uint handle, ulong periodNs);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_timer_wait")]
    internal static partial OsResult Wait(uint handle, TimerEvent* outEvent, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_timer_encoder_read")]
    internal static partial OsResult EncoderRead(uint handle, TimerEncoderSample* outSample);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_timer_encoder_reset")]
    internal static partial OsResult EncoderReset(uint handle, long initialPosition);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_timer_capture_read")]
    internal static partial OsResult CaptureRead(uint handle, TimerCaptureSample* outSample);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_timer_capture_wait")]
    internal static partial OsResult CaptureWait(uint handle, TimerCaptureSample* outSample, OsDeadline deadline);
}

internal static unsafe partial class NativeRtc
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_close")]
    internal static partial OsResult Close(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_abort")]
    internal static partial OsResult Abort(uint handle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_get_info")]
    internal static partial OsResult GetInfo(uint handle, RtcInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_get_state")]
    internal static partial OsResult GetState(uint handle, RtcState* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_get_time")]
    internal static partial OsResult GetTime(uint handle, RtcTime* outTime, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_set_time")]
    internal static partial OsResult SetTime(uint handle, RtcTime* time, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_set_alarm")]
    internal static partial OsResult SetAlarm(uint handle, byte alarmId, RtcAlarmConfig* cfg, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_cancel_alarm")]
    internal static partial OsResult CancelAlarm(uint handle, byte alarmId, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_wait_alarm")]
    internal static partial OsResult WaitAlarm(uint handle, uint alarmMask, RtcAlarmEvent* outEvent, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_backup_read")]
    internal static partial OsResult BackupRead(uint handle, uint index, uint* outValue, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_backup_write")]
    internal static partial OsResult BackupWrite(uint handle, uint index, uint value, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_set_calibration_ppb")]
    internal static partial OsResult SetCalibrationPpb(uint handle, int ppb, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_get_calibration_ppb")]
    internal static partial OsResult GetCalibrationPpb(uint handle, int* outPpb, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_is_leap_year")]
    internal static partial byte IsLeapYear(ushort year);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_days_in_month")]
    internal static partial byte DaysInMonth(ushort year, byte month);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_weekday")]
    internal static partial byte Weekday(ushort year, byte month, byte day);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_time_is_valid")]
    internal static partial byte TimeIsValid(RtcTime* time);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_time_to_unix")]
    internal static partial OsResult TimeToUnix(RtcTime* time, long* outUnixSec, uint* outNsec);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rtc_unix_to_time")]
    internal static partial OsResult UnixToTime(long unixSec, uint nsec, RtcTime* outTime);
}

internal static unsafe partial class NativeWdt
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_wdt_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_wdt_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_wdt_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_wdt_close")]
    internal static partial OsResult Close(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_wdt_get_info")]
    internal static partial OsResult GetInfo(uint handle, WdtInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_wdt_get_state")]
    internal static partial OsResult GetState(uint handle, WdtState* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_wdt_start")]
    internal static partial OsResult Start(uint handle, WdtConfig* cfg);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_wdt_feed")]
    internal static partial OsResult Feed(uint handle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_wdt_stop")]
    internal static partial OsResult Stop(uint handle);
}

internal static unsafe partial class NativeCrc
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_crc_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_crc_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_crc_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_crc_close")]
    internal static partial OsResult Close(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_crc_abort")]
    internal static partial OsResult Abort(uint handle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_crc_get_info")]
    internal static partial OsResult GetInfo(uint handle, CrcInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_crc_get_state")]
    internal static partial OsResult GetState(uint handle, CrcState* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_crc_config_from_preset")]
    internal static partial OsResult ConfigFromPreset(uint preset, CrcConfig* outCfg);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_crc_stream_init")]
    internal static partial OsResult StreamInit(NativeCrcStream* stream, CrcConfig* cfg);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_crc_stream_finish")]
    internal static partial OsResult StreamFinish(NativeCrcStream* stream, uint* outCrc);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_crc_stream_update_timed")]
    internal static partial OsResult StreamUpdateTimed(
        uint handle,
        NativeCrcStream* stream,
        byte* data,
        nuint len,
        OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_crc_compute_timed")]
    internal static partial OsResult ComputeTimed(
        uint handle,
        CrcConfig* cfg,
        byte* data,
        nuint len,
        uint* outCrc,
        OsDeadline deadline);
}

internal static unsafe partial class NativeRng
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_rng_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rng_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rng_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rng_close")]
    internal static partial OsResult Close(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rng_abort")]
    internal static partial OsResult Abort(uint handle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rng_get_info")]
    internal static partial OsResult GetInfo(uint handle, RngInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rng_get_state")]
    internal static partial OsResult GetState(uint handle, RngState* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rng_fill")]
    internal static partial OsResult Fill(uint handle, byte* buf, nuint len, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rng_read_u32")]
    internal static partial OsResult ReadU32(uint handle, uint* outValue, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_rng_read_u64")]
    internal static partial OsResult ReadU64(uint handle, ulong* outValue, OsDeadline deadline);
}

internal static unsafe partial class NativeMtd
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_mtd_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_mtd_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_mtd_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_mtd_close")]
    internal static partial OsResult Close(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_mtd_get_info")]
    internal static partial OsResult GetInfo(uint handle, MtdInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_mtd_get_state")]
    internal static partial OsResult GetState(uint handle, MtdState* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_mtd_read")]
    internal static partial OsResult Read(uint handle, ulong offset, byte* buf, uint len, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_mtd_write")]
    internal static partial OsResult Write(uint handle, ulong offset, byte* buf, uint len, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_mtd_erase")]
    internal static partial OsResult Erase(uint handle, ulong offset, ulong len, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_mtd_xip_enter")]
    internal static partial OsResult XipEnter(uint handle, NativeMtdXipView* outView, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_mtd_xip_exit")]
    internal static partial OsResult XipExit(uint handle);
}

internal static unsafe partial class NativeBlock
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_close")]
    internal static partial OsResult Close(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_abort")]
    internal static partial OsResult Abort(uint handle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_get_info")]
    internal static partial OsResult GetInfo(uint handle, NativeBlockInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_get_state")]
    internal static partial OsResult GetState(uint handle, BlockState* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_read")]
    internal static partial OsResult Read(uint handle, ulong startLba, byte* buf, uint sectorCount, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_write")]
    internal static partial OsResult Write(uint handle, ulong startLba, byte* buf, uint sectorCount, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_sync")]
    internal static partial OsResult Sync(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_trim")]
    internal static partial OsResult Trim(uint handle, ulong startLba, ulong sectorCount, OsDeadline deadline);

    /* ===== Block Automount ===== */

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_automount_start")]
    internal static partial OsResult AutomountStart(
        NativeAlias* alias,
        byte* mountPoint,
        byte* fsType);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_automount_start_path")]
    internal static partial OsResult AutomountStartPath(
        byte* path,
        byte* mountPoint,
        byte* fsType);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_automount_stop_all")]
    internal static partial OsResult AutomountStopAll();

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_automount_stop_alias")]
    internal static partial OsResult AutomountStopAlias(NativeAlias* alias);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_automount_stop_path")]
    internal static partial OsResult AutomountStopPath(byte* path);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_automount_suspend")]
    internal static partial OsResult AutomountSuspend(NativeAlias* alias, byte force);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_automount_resume")]
    internal static partial OsResult AutomountResume(NativeAlias* alias);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_automount_suspend_path")]
    internal static partial OsResult AutomountSuspendPath(byte* path, byte force);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_automount_resume_path")]
    internal static partial OsResult AutomountResumePath(byte* path);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_automount_get_info_alias")]
    internal static partial OsResult AutomountGetInfoAlias(
        NativeAlias* alias,
        NativeBlockAutomountInfo* outInfo,
        byte* devPathBuf,
        nuint devPathBufSize,
        byte* mountPointBuf,
        nuint mountPointBufSize);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_automount_get_info_path")]
    internal static partial OsResult AutomountGetInfoPath(
        byte* path,
        NativeBlockAutomountInfo* outInfo,
        byte* devPathBuf,
        nuint devPathBufSize,
        byte* mountPointBuf,
        nuint mountPointBufSize);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_automount_count")]
    internal static partial uint AutomountCount();

    [LibraryImport(NativeLib.Name, EntryPoint = "os_block_automount_get_info_at")]
    internal static partial OsResult AutomountGetInfoAt(
        uint index,
        NativeBlockAutomountInfo* outInfo,
        byte* devPathBuf,
        nuint devPathBufSize,
        byte* mountPointBuf,
        nuint mountPointBufSize);
}

internal static unsafe partial class NativeEth
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_eth_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_eth_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_eth_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_eth_close")]
    internal static partial OsResult Close(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_eth_get_info")]
    internal static partial OsResult GetInfo(uint handle, NativeEthInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_eth_get_state")]
    internal static partial OsResult GetState(uint handle, EthState* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_eth_phy_read")]
    internal static partial OsResult PhyRead(uint handle, byte reg, ushort* outVal);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_eth_phy_write")]
    internal static partial OsResult PhyWrite(uint handle, byte reg, ushort val);
}
