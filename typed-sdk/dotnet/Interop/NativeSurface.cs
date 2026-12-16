using System.Runtime.InteropServices;

namespace NuttX.Typed.Interop;

/// <summary>
/// Blittable mirror of C <c>os_surface</c> in <c>nuttx/typed/surface.h</c>
/// (32 bytes on 32-bit targets, 40 bytes on 64-bit targets).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NativeSurfaceDesc
{
    public nint Addr;
    public uint SizeBytes;
    public uint StrideBytes;
    public PixelFormat Format;
    public ushort Width;
    public ushort Height;
    public ushort CpuDirtyY0;
    public ushort CpuDirtyY1;
    public ushort HwDirtyY0;
    public ushort HwDirtyY1;
    public byte Flags;
    public byte MapState;
    public byte CpuBandCroppable;
}

internal static unsafe partial class NativeSurface
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_dotnet_surface_size")]
    internal static partial uint GetSurfaceSize();

    [LibraryImport(NativeLib.Name, EntryPoint = "os_surface_wrap_ro")]
    internal static partial OsResult WrapReadOnly(
        byte* cpuAddr,
        uint sizeBytes,
        uint strideBytes,
        OsSurfaceSpec* spec,
        nint outSurf);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_surface_free")]
    internal static partial OsResult Free(nint surf);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_surface_map_cpu")]
    internal static partial OsResult MapCpu(
        nint surf,
        uint mode,
        byte** outPtr);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_surface_map_cpu_rect")]
    internal static partial OsResult MapCpuRect(
        nint surf,
        OsRect rect,
        byte** outBasePtr);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_surface_map_cpu_ro")]
    internal static partial OsResult MapCpuReadOnly(
        nint surf,
        byte** outPtr);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_surface_unmap_cpu")]
    internal static partial OsResult UnmapCpu(nint surf);
}
