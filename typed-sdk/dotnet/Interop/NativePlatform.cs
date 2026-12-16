using System.Runtime.InteropServices;

namespace NuttX.Typed.Interop;

[StructLayout(LayoutKind.Sequential)]
internal struct NativeMemoryWindow
{
    public nint Name;
    public nuint CpuBase;
    public nuint DmaBase;
    public nuint Size;
    public ulong MasterMask;
    public byte Access;
    public byte CachePolicy;
    public ushort CacheLineBytes;
}

[StructLayout(LayoutKind.Sequential)]
internal struct NativeAliasEntry
{
    public nint Alias;
    public uint Family;
    public byte Optional;
    public nint Target;
    public nint Compatible;
}

[StructLayout(LayoutKind.Sequential)]
internal struct NativeDeviceInfo
{
    public nint Name;
    public nint Handle;
    public uint Family;
    public uint State;
}

internal static unsafe partial class NativePlatform
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_dtb_valid")]
    internal static partial byte DtbValid(
        byte* blob,
        uint maxBytes,
        byte* expectedFingerprint);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dtb_check")]
    internal static partial byte DtbCheck(
        byte* blob,
        uint maxBytes,
        byte* expectedFingerprint,
        uint* outBootFlags);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_platform_apply_dtb")]
    internal static partial OsResult ApplyDtb(
        byte* blob,
        uint blobBytes);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_platform_memory_windows")]
    internal static partial NativeMemoryWindow* MemoryWindows(uint* outCount);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_platform_get_boot_flags")]
    internal static partial uint GetBootFlags();

    [LibraryImport(NativeLib.Name, EntryPoint = "os_platform_board_name")]
    internal static partial nint BoardName();

    [LibraryImport(NativeLib.Name, EntryPoint = "os_platform_system_clock_hz")]
    internal static partial ulong SystemClockHz();

    [LibraryImport(NativeLib.Name, EntryPoint = "os_platform_device_count")]
    internal static partial uint DeviceCount();

    [LibraryImport(NativeLib.Name, EntryPoint = "os_platform_alias_count")]
    internal static partial uint AliasCount();

    [LibraryImport(NativeLib.Name, EntryPoint = "os_platform_alias_at")]
    internal static partial byte AliasAt(
        uint index,
        NativeAliasEntry* outEntry);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_platform_last_boot_error")]
    internal static partial nint LastBootError();

    [LibraryImport(NativeLib.Name, EntryPoint = "os_platform_last_overlay_error")]
    internal static partial nuint LastOverlayError(
        byte* buf,
        nuint cap);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_platform_resolve_alias")]
    internal static partial OsResult ResolveAlias(
        byte* aliasName,
        byte optional,
        uint expectedFamily,
        nint* outDev);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_platform_resolve_path")]
    internal static partial OsResult ResolvePath(
        byte* path,
        uint expectedFamily,
        nint* outDev);

    /* ===== abi_bridge.c exports ===== */

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_device_info_at")]
    internal static partial OsResult DeviceInfoAt(
        uint index,
        NativeDeviceInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_device_info_find")]
    internal static partial OsResult DeviceInfoFind(
        byte* name,
        NativeDeviceInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_device_info_from_handle")]
    internal static partial OsResult DeviceInfoFromHandle(
        nint dev,
        NativeDeviceInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_chosen_console")]
    internal static partial OsResult ChosenConsole(NativeDeviceInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_default_dtb")]
    internal static partial OsResult DefaultDtb(
        byte** outBlob,
        uint* outSize);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_expected_fingerprint")]
    internal static partial OsResult ExpectedFingerprint(byte* outFp);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_overlay_max_bytes")]
    internal static partial uint OverlayMaxBytes();
}
