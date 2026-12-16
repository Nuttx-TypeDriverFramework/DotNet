using System.Runtime.InteropServices;

namespace NuttX.Typed.Interop;

[StructLayout(LayoutKind.Sequential)]
internal struct NativeMemoryTopology
{
    public nint Windows;
    public uint WindowCount;
    public nint CacheOps;
    public nint Heaps;
    public uint HeapCount;
}

[StructLayout(LayoutKind.Sequential)]
internal struct NativeDmaHeapDesc
{
    public nint Name;
    public nuint CpuBase;
    public nuint DmaBase;
    public nuint Size;
    public ulong MasterMask;
    public byte Preference;
    public byte UseKrnHeap;
}

[StructLayout(LayoutKind.Sequential)]
internal struct NativeDmaHeapInfo
{
    public nint WindowName;
    public nuint NameLen;
    public nuint CpuBase;
    public nuint TotalBytes;
    public nuint UsedBytes;
    public nuint FreeBytes;
    public nuint LargestFreeBytes;
    public ulong MasterMask;
    public uint AllocCount;
    public byte Preference;
}

internal static unsafe partial class NativeMemory
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_dma_get_memory_topology")]
    internal static partial NativeMemoryTopology* GetMemoryTopology();

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dma_cache_line_bytes")]
    internal static partial uint CacheLineBytes();

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dma_max_bounce_block")]
    internal static partial uint MaxBounceBlock(byte masterId);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dma_register_heap")]
    internal static partial OsResult RegisterHeap(NativeDmaHeapDesc* desc);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dma_unregister_heap")]
    internal static partial OsResult UnregisterHeap(byte* heapName);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dma_alloc")]
    internal static partial OsResult Alloc(
        byte masterId,
        uint policy,
        nuint bytes,
        nuint align,
        byte** outCpuAddr,
        nuint* outDmaAddr);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dma_alloc_from_heap")]
    internal static partial OsResult AllocFromHeap(
        byte* heapName,
        nuint bytes,
        nuint align,
        byte** outCpuAddr,
        nuint* outDmaAddr);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dma_free")]
    internal static partial OsResult Free(byte* cpuAddr);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dma_resolve_range")]
    internal static partial OsResult ResolveRange(
        byte masterId,
        nuint cpuAddr,
        nuint len,
        byte reqAccess,
        nuint* outDmaAddr);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dma_check_cpu_access")]
    internal static partial OsResult CheckCpuAccess(
        nuint addr,
        nuint len,
        byte reqAccess);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dma_sync_range")]
    internal static partial OsResult SyncRange(
        nuint cpuAddr,
        nuint len,
        uint op);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dma_heap_count")]
    internal static partial uint HeapCount();

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dma_get_heap_info")]
    internal static partial OsResult GetHeapInfo(
        uint index,
        NativeDmaHeapInfo* outInfo,
        byte* nameBuf,
        nuint nameBufSize);
}
