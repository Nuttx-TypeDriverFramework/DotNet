using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

[assembly: DisableRuntimeMarshalling]

namespace NuttX.Typed.Tests;

[StructLayout(LayoutKind.Sequential)]
internal struct NativeAbiEntry
{
    public nint Name;
    public nint Field1Name;
    public nint Field2Name;
    public nint Field3Name;
    public uint Size;
    public uint Align;
    public uint Field1Off;
    public uint Field2Off;
    public uint Field3Off;
    public uint Reserved;
}

internal static unsafe partial class TestHostInterop
{
    internal const string LibName = "typed_dotnet_host";

    private static string? s_resolvedDllPath;
    private static nint s_loadedHandle;

    internal static nint NativeLibraryHandle
    {
        get
        {
            if (s_loadedHandle == nint.Zero && s_resolvedDllPath is not null)
            {
                s_loadedHandle = NativeLibrary.Load(s_resolvedDllPath);
            }

            return s_loadedHandle;
        }
    }

    internal static void InitializeResolver(string? explicitDllPath)
    {
        s_resolvedDllPath = LocateNativeDll(explicitDllPath);
        if (s_resolvedDllPath is null)
        {
            throw new DllNotFoundException(
                "Could not locate typed_dotnet_host.dll. Build modules/DotNet/typed-sdk/tests/native_host_lib " +
                "into build/dotnet-sdk-host/ or pass --host-dll <path>.");
        }

        NativeLibrary.SetDllImportResolver(typeof(OsResult).Assembly, ResolveDll);
        NativeLibrary.SetDllImportResolver(typeof(TestHostInterop).Assembly, ResolveDll);
    }

    private static nint ResolveDll(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (!string.Equals(libraryName, LibName, StringComparison.Ordinal))
        {
            return nint.Zero;
        }

        if (s_loadedHandle != nint.Zero)
        {
            return s_loadedHandle;
        }

        if (s_resolvedDllPath is not null && NativeLibrary.TryLoad(s_resolvedDllPath, out nint handle))
        {
            s_loadedHandle = handle;
            return handle;
        }

        return nint.Zero;
    }

    private static string? LocateNativeDll(string? explicitPath)
    {
        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            candidates.Add(Path.GetFullPath(explicitPath));
        }

        string? envPath = Environment.GetEnvironmentVariable("NUTTX_HOST_DLL");
        if (!string.IsNullOrWhiteSpace(envPath))
        {
            candidates.Add(Path.GetFullPath(envPath));
        }

        string fileName = OperatingSystem.IsWindows()
            ? "typed_dotnet_host.dll"
            : OperatingSystem.IsMacOS()
                ? "typed_dotnet_host.dylib"
                : "typed_dotnet_host.so";

        candidates.Add(Path.Combine(AppContext.BaseDirectory, fileName));

        string? dir = Environment.CurrentDirectory;
        for (int depth = 0; depth < 8 && dir is not null; depth++)
        {
            candidates.Add(Path.Combine(dir, "build", "dotnet-sdk-host", fileName));
            dir = Directory.GetParent(dir)?.FullName;
        }

        dir = AppContext.BaseDirectory;
        for (int depth = 0; depth < 10 && dir is not null; depth++)
        {
            candidates.Add(Path.Combine(dir, "build", "dotnet-sdk-host", fileName));
            dir = Directory.GetParent(dir)?.FullName;
        }

        foreach (string c in candidates)
        {
            if (File.Exists(c))
            {
                return c;
            }
        }

        return null;
    }

    internal static void ResetFixture()
    {
        OsResult res = FixtureInit();
        if (res.IsFailed)
        {
            string bootErr = DeviceTree.GetLastBootError();
            throw new InvalidOperationException(
                $"os_dotnet_test_fixture_init() failed: {res} (last_boot_error='{bootErr}')");
        }
    }

    internal static ReadOnlySpan<byte> GetValidOverlayDtb()
    {
        byte* blob = null;
        uint size = 0;
        GetValidOverlayDtbNative(&blob, &size);
        return blob != null && size > 0 ? new ReadOnlySpan<byte>(blob, checked((int)size)) : ReadOnlySpan<byte>.Empty;
    }

    internal static ReadOnlySpan<byte> GetBadOverlayDtb()
    {
        byte* blob = null;
        uint size = 0;
        GetBadOverlayDtbNative(&blob, &size);
        return blob != null && size > 0 ? new ReadOnlySpan<byte>(blob, checked((int)size)) : ReadOnlySpan<byte>.Empty;
    }

    [LibraryImport(LibName, EntryPoint = "os_dotnet_test_abi_check_count")]
    internal static partial uint AbiCheckCount();

    [LibraryImport(LibName, EntryPoint = "os_dotnet_test_abi_check_at")]
    internal static partial int AbiCheckAt(uint index, NativeAbiEntry* outEntry);

    [LibraryImport(LibName, EntryPoint = "os_dotnet_test_fixture_init")]
    internal static partial OsResult FixtureInit();

    [LibraryImport(LibName, EntryPoint = "os_dotnet_test_get_valid_overlay_dtb")]
    private static partial void GetValidOverlayDtbNative(byte** outBlob, uint* outSize);

    [LibraryImport(LibName, EntryPoint = "os_dotnet_test_get_bad_overlay_dtb")]
    private static partial void GetBadOverlayDtbNative(byte** outBlob, uint* outSize);

    [LibraryImport(LibName, EntryPoint = "os_dotnet_test_sdram_region")]
    internal static partial void GetSdramRegion(nuint* outCpuBase, nuint* outDmaBase, uint* outSize);

    [LibraryImport(LibName, EntryPoint = "os_dotnet_test_ro_region")]
    internal static partial void GetRoRegion(nuint* outCpuBase, uint* outSize);

    [LibraryImport(LibName, EntryPoint = "os_dotnet_test_cache_stats")]
    internal static partial void GetCacheStats(uint* outClean, uint* outInv, uint* outCi);

    [LibraryImport(LibName, EntryPoint = "os_dotnet_test_uart_inject_rx")]
    internal static partial void UartInjectRx(byte* data, uint len);

    [LibraryImport(LibName, EntryPoint = "os_dotnet_test_uart_take_tx")]
    internal static partial uint UartTakeTx(byte* outBuf, uint cap);

    [LibraryImport(LibName, EntryPoint = "os_dotnet_test_gpio_btn_edge")]
    internal static partial void GpioBtnEdge(uint rising);

    [LibraryImport(LibName, EntryPoint = "os_dotnet_test_timer_fire_expire")]
    internal static partial void TimerFireExpire(uint oneshotStop);

    [LibraryImport(LibName, EntryPoint = "os_dotnet_test_rtc_fire_alarm")]
    internal static partial void RtcFireAlarm(byte alarmId);

    [LibraryImport(LibName, EntryPoint = "os_dotnet_test_display_fire_vsync")]
    internal static partial void DisplayFireVsync();

    [LibraryImport(LibName, EntryPoint = "os_dotnet_test_display_fire_reload_done")]
    internal static partial void DisplayFireReloadDone();
}
