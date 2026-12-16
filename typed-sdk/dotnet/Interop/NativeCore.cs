using System.Runtime.InteropServices;

namespace NuttX.Typed.Interop;

internal static partial class NativeCore
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_typed_now_ns")]
    internal static partial ulong NowNs();

    [LibraryImport(NativeLib.Name, EntryPoint = "os_typed_sleep_us")]
    internal static partial void SleepUs(uint us);
}
