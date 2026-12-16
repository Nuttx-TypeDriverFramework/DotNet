using System.Buffers;
using System.Text;
using NuttX.Typed.Interop;
using NativeDma = NuttX.Typed.Interop.NativeMemory;

namespace NuttX.Typed;

/// <summary>
/// Multi-domain DMA memory allocator, heap manager, topology inspector, and cache sync facade.
/// </summary>
public static unsafe class MemoryManager
{
    public static uint CacheLineBytes => NativeDma.CacheLineBytes();

    public static uint MaxBounceBlock(byte dmaMasterId = 0) => NativeDma.MaxBounceBlock(dmaMasterId);

    public static int HeapCount => checked((int)NativeDma.HeapCount());

    public static OsResult TryAllocateFromHeap(
        string heapName,
        int size,
        out NativeBuffer? buffer,
        int alignment = 0)
    {
        buffer = null;
        if (!Utf8PathHelper.IsValidNonEmpty(heapName) || size <= 0 || !IsValidAlignment(alignment))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Memory);
        }

        var state = new AllocState((nuint)size, (nuint)alignment);
        OsResult res = Utf8PathHelper.WithUtf8NullTerminated(
            heapName,
            ref state,
            static (byte* namePtr, ref AllocState s) =>
            {
                byte* cpuPtr = null;
                nuint dmaAddr = 0;
                OsResult r = NativeDma.AllocFromHeap(namePtr, s.Size, s.Alignment, &cpuPtr, &dmaAddr);
                s.CpuAddr = (nint)cpuPtr;
                s.DmaAddr = dmaAddr;
                return r;
            });

        return TryCreateBufferOrRollback(res, (byte*)state.CpuAddr, state.DmaAddr, size, heapName, out buffer);
    }

    public static NativeBuffer AllocateFromHeap(string heapName, int size, int alignment = 0)
    {
        ArgumentNullException.ThrowIfNull(heapName);
        TryAllocateFromHeap(heapName, size, out NativeBuffer? buffer, alignment)
            .ThrowIfFailed($"MemoryManager.AllocateFromHeap({heapName})");
        return buffer!;
    }

    public static OsResult TryAllocateInWindow(
        string windowName,
        int size,
        out NativeBuffer? buffer,
        int alignment = 0)
    {
        buffer = null;
        if (!Utf8PathHelper.IsValidNonEmpty(windowName) || size <= 0 || !IsValidAlignment(alignment))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Memory);
        }

        MemoryWindowInfo[] windows = GetMemoryWindows();
        MemoryWindowInfo targetWindow = default;
        bool foundWindow = false;
        for (int i = 0; i < windows.Length; i++)
        {
            if (string.Equals(windows[i].Name, windowName, StringComparison.OrdinalIgnoreCase))
            {
                targetWindow = windows[i];
                foundWindow = true;
                break;
            }
        }

        if (!foundWindow || targetWindow.Size == 0)
        {
            return OsResult.FromError(OsStatusCode.NotFound, OsErrorDomain.Memory);
        }

        if ((targetWindow.Access & MemoryAccess.ReadWrite) != MemoryAccess.ReadWrite)
        {
            return OsResult.FromError(OsStatusCode.PermissionDenied, OsErrorDomain.Memory);
        }

        const int MaxRescans = 2;
        var candidates = new List<MemoryHeapInfo>();
        for (int attempt = 0; attempt <= MaxRescans; attempt++)
        {
            candidates.Clear();
            uint heapCount = NativeDma.HeapCount();
            int minCap = (int)Math.Min(heapCount, 64u);
            if (candidates.Capacity < minCap)
            {
                candidates.Capacity = minCap;
            }

            bool needRescan = false;
            for (uint i = 0; i < heapCount; i++)
            {
                OsResult heapRes = TryGetHeapInfoCore(i, out MemoryHeapInfo h);
                if (heapRes.IsFailed)
                {
                    if (heapRes.Code == OsStatusCode.NotFound)
                    {
                        if (attempt < MaxRescans)
                        {
                            needRescan = true;
                            break;
                        }

                        continue;
                    }

                    return heapRes;
                }

                if (h.TotalBytes > 0
                    && SpanContainedInRange(targetWindow.CpuBase, targetWindow.Size, h.BaseAddress, h.TotalBytes))
                {
                    candidates.Add(h);
                }
            }

            if (!needRescan)
            {
                break;
            }
        }

        if (candidates.Count == 0)
        {
            return OsResult.FromError(OsStatusCode.NotFound, OsErrorDomain.Memory);
        }

        candidates.Sort(static (a, b) =>
        {
            int prefCmp = a.Preference.CompareTo(b.Preference);
            if (prefCmp != 0)
            {
                return prefCmp;
            }

            return b.LargestFreeBytes.CompareTo(a.LargestFreeBytes);
        });

        OsResult lastResult = OsResult.FromError(OsStatusCode.NoMemory, OsErrorDomain.Memory);
        bool sawNoMemory = false;
        for (int i = 0; i < candidates.Count; i++)
        {
            OsResult res = TryAllocateFromHeap(candidates[i].Name, size, out buffer, alignment);
            if (res.IsOk)
            {
                return OsResult.Ok;
            }

            if (res.Code == OsStatusCode.NoMemory)
            {
                sawNoMemory = true;
                lastResult = res;
                continue;
            }

            if (res.Code == OsStatusCode.NotFound)
            {
                if (!sawNoMemory)
                {
                    lastResult = res;
                }

                continue;
            }

            return res;
        }

        return lastResult;
    }

    public static NativeBuffer AllocateInWindow(string windowName, int size, int alignment = 0)
    {
        ArgumentNullException.ThrowIfNull(windowName);
        TryAllocateInWindow(windowName, size, out NativeBuffer? buffer, alignment)
            .ThrowIfFailed($"MemoryManager.AllocateInWindow({windowName})");
        return buffer!;
    }

    public static OsResult TryAllocate(
        int size,
        out NativeBuffer? buffer,
        MemoryAllocPolicy policy = MemoryAllocPolicy.Fast,
        byte dmaMasterId = 0,
        int alignment = 0)
    {
        buffer = null;
        if (size <= 0 || !IsValidAlignment(alignment))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Memory);
        }

        byte* cpuPtr = null;
        nuint dmaAddr = 0;
        OsResult res = NativeDma.Alloc(dmaMasterId, (uint)policy, (nuint)size, (nuint)alignment, &cpuPtr, &dmaAddr);
        return TryCreateBufferOrRollback(res, cpuPtr, dmaAddr, size, heapName: null, out buffer);
    }

    public static NativeBuffer Allocate(
        int size,
        MemoryAllocPolicy policy = MemoryAllocPolicy.Fast,
        byte dmaMasterId = 0,
        int alignment = 0)
    {
        TryAllocate(size, out NativeBuffer? buffer, policy, dmaMasterId, alignment)
            .ThrowIfFailed("MemoryManager.Allocate");
        return buffer!;
    }

    /// <summary>
    /// Returns the active DMA memory windows, preferring the live runtime DMA memory topology
    /// (<c>os_dma_get_memory_topology</c>) and falling back to boot-time DTB windows if
    /// runtime topology has not been initialized.
    /// Contrast with <see cref="DeviceTree.GetMemoryWindows"/>, which prefers the static
    /// boot-time DTB window table.
    /// </summary>
    public static MemoryWindowInfo[] GetMemoryWindows()
    {
        NativeMemoryWindow* windows = GetNativeWindows(out uint count);
        return ReadWindowArray(windows, count);
    }

    public static bool TryGetHeapInfo(int index, out MemoryHeapInfo info)
    {
        info = default;
        if (index < 0)
        {
            return false;
        }

        return TryGetHeapInfoCore((uint)index, out info).IsOk;
    }

    private static OsResult TryGetHeapInfoCore(uint index, out MemoryHeapInfo info)
    {
        info = default;

        const int StackCap = 128;
        byte* stackName = stackalloc byte[StackCap];
        NativeDmaHeapInfo raw = default;

        OsResult res = NativeDma.GetHeapInfo(index, &raw, stackName, StackCap);
        if (res.IsFailed)
        {
            return res;
        }

        string name;
        if (raw.NameLen == 0)
        {
            name = string.Empty;
        }
        else if (raw.NameLen < StackCap)
        {
            name = Encoding.UTF8.GetString(new ReadOnlySpan<byte>(stackName, (int)raw.NameLen));
        }
        else
        {
            const int MaxNameRetries = 3;
            int required = checked((int)raw.NameLen + 1);
            string? resolvedName = null;

            for (int attempt = 0; attempt < MaxNameRetries; attempt++)
            {
                byte[] rented = ArrayPool<byte>.Shared.Rent(required);
                try
                {
                    fixed (byte* rentedPtr = rented)
                    {
                        NativeDmaHeapInfo retryRaw = default;
                        OsResult retryRes = NativeDma.GetHeapInfo(index, &retryRaw, rentedPtr, (nuint)required);
                        if (retryRes.IsFailed)
                        {
                            return retryRes;
                        }

                        raw = retryRaw;
                        if (retryRaw.NameLen == 0)
                        {
                            resolvedName = string.Empty;
                            break;
                        }

                        if (retryRaw.NameLen < (nuint)required)
                        {
                            resolvedName = Encoding.UTF8.GetString(rented.AsSpan(0, (int)retryRaw.NameLen));
                            break;
                        }

                        required = checked((int)retryRaw.NameLen + 1);
                    }
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(rented);
                }
            }

            if (resolvedName is null)
            {
                return OsResult.FromError(OsStatusCode.Busy, OsErrorDomain.Memory);
            }

            name = resolvedName;
        }

        info = new MemoryHeapInfo(
            Name: name,
            BaseAddress: raw.CpuBase,
            TotalBytes: raw.TotalBytes,
            UsedBytes: raw.UsedBytes,
            FreeBytes: raw.FreeBytes,
            LargestFreeBytes: raw.LargestFreeBytes,
            MasterMask: raw.MasterMask,
            AllocationCount: raw.AllocCount,
            Preference: (MemoryHeapTier)raw.Preference);
        return OsResult.Ok;
    }

    public static MemoryHeapInfo[] GetHeaps()
    {
        uint count = NativeDma.HeapCount();
        if (count == 0)
        {
            return Array.Empty<MemoryHeapInfo>();
        }

        var list = new List<MemoryHeapInfo>((int)Math.Min(count, 64u));
        for (uint i = 0; i < count; i++)
        {
            if (TryGetHeapInfo((int)i, out MemoryHeapInfo info))
            {
                list.Add(info);
            }
        }

        return list.ToArray();
    }

    public static OsResult TryRegisterHeap(
        string name,
        nuint baseAddress,
        nuint size,
        MemoryHeapTier preference,
        nuint dmaBaseAddress = 0,
        ulong masterMask = 0)
    {
        if (!Utf8PathHelper.IsValidNonEmpty(name) || baseAddress == 0 || size == 0)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Memory);
        }

        ulong effectiveMasterMask = masterMask;
        if (effectiveMasterMask == 0)
        {
            NativeMemoryWindow* windows = GetNativeWindows(out uint count);
            for (uint i = 0; i < count; i++)
            {
                NativeMemoryWindow* w = &windows[i];
                if (SpanContainedInRange(w->CpuBase, w->Size, baseAddress, size))
                {
                    effectiveMasterMask = w->MasterMask;
                    break;
                }
            }
        }

        var state = new RegisterHeapState(baseAddress, dmaBaseAddress, size, effectiveMasterMask, (byte)preference);
        return Utf8PathHelper.WithUtf8NullTerminated(
            name,
            state,
            static (byte* namePtr, RegisterHeapState s) =>
            {
                NativeDmaHeapDesc desc = new()
                {
                    Name = (nint)namePtr,
                    CpuBase = s.CpuBase,
                    DmaBase = s.DmaBase,
                    Size = s.Size,
                    MasterMask = s.MasterMask,
                    Preference = s.Preference,
                    UseKrnHeap = 0
                };
                return NativeDma.RegisterHeap(&desc);
            });
    }

    public static void RegisterHeap(
        string name,
        nuint baseAddress,
        nuint size,
        MemoryHeapTier preference,
        nuint dmaBaseAddress = 0,
        ulong masterMask = 0)
    {
        ArgumentNullException.ThrowIfNull(name);
        TryRegisterHeap(name, baseAddress, size, preference, dmaBaseAddress, masterMask)
            .ThrowIfFailed($"MemoryManager.RegisterHeap({name})");
    }

    public static OsResult TryUnregisterHeap(string name)
    {
        if (!Utf8PathHelper.IsValidNonEmpty(name))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Memory);
        }

        return Utf8PathHelper.WithUtf8NullTerminated(
            name,
            static (byte* namePtr) => NativeDma.UnregisterHeap(namePtr));
    }

    public static void UnregisterHeap(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        TryUnregisterHeap(name).ThrowIfFailed($"MemoryManager.UnregisterHeap({name})");
    }

    public static OsResult TryResolveRange(
        nint cpuAddress,
        int length,
        byte masterId,
        out DmaRangeInfo info,
        MemoryAccess requiredAccess = MemoryAccess.ReadWrite)
    {
        info = default;
        if (cpuAddress == 0 || length <= 0)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Memory);
        }

        nuint dmaAddr = 0;
        OsResult res = NativeDma.ResolveRange(masterId, (nuint)cpuAddress, (nuint)length, (byte)requiredAccess, &dmaAddr);
        if (res.IsFailed)
        {
            return res;
        }

        string? windowName = null;
        ushort cacheLineBytes = 0;
        bool isCacheable = false;

        NativeMemoryWindow* windows = GetNativeWindows(out uint count);
        for (uint i = 0; i < count; i++)
        {
            NativeMemoryWindow* w = &windows[i];
            if (SpanContainedInRange(w->CpuBase, w->Size, (nuint)cpuAddress, (nuint)length))
            {
                windowName = Utf8PathHelper.PtrToStringUtf8OrEmpty(w->Name);
                cacheLineBytes = w->CacheLineBytes;
                isCacheable = (CachePolicy)w->CachePolicy != CachePolicy.None;
                break;
            }
        }

        info = new DmaRangeInfo(dmaAddr, isCacheable, cacheLineBytes, windowName);
        return OsResult.Ok;
    }

    public static DmaRangeInfo ResolveRange(
        nint cpuAddress,
        int length,
        byte masterId = 0,
        MemoryAccess requiredAccess = MemoryAccess.ReadWrite)
    {
        TryResolveRange(cpuAddress, length, masterId, out DmaRangeInfo info, requiredAccess)
            .ThrowIfFailed("MemoryManager.ResolveRange");
        return info;
    }

    public static OsResult CheckCpuAccess(nint cpuAddress, int length, MemoryAccess required)
    {
        if (cpuAddress == 0 || length <= 0)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Memory);
        }

        return NativeDma.CheckCpuAccess((nuint)cpuAddress, (nuint)length, (byte)required);
    }

    public static OsResult TrySyncRange(nint cpuAddress, int length, DmaSyncOp op)
    {
        if (cpuAddress == 0 || length <= 0)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Memory);
        }

        return NativeDma.SyncRange((nuint)cpuAddress, (nuint)length, (uint)op);
    }

    public static void SyncRange(nint cpuAddress, int length, DmaSyncOp op)
    {
        TrySyncRange(cpuAddress, length, op).ThrowIfFailed("MemoryManager.SyncRange");
    }

    internal static MemoryWindowInfo[] ReadWindowArray(NativeMemoryWindow* windows, uint count)
    {
        if (windows == null || count == 0)
        {
            return Array.Empty<MemoryWindowInfo>();
        }

        var result = new MemoryWindowInfo[count];
        for (uint i = 0; i < count; i++)
        {
            NativeMemoryWindow w = windows[i];
            result[i] = new MemoryWindowInfo(
                Name: Utf8PathHelper.PtrToStringUtf8OrEmpty(w.Name),
                CpuBase: w.CpuBase,
                DmaBase: w.DmaBase,
                Size: w.Size,
                MasterMask: w.MasterMask,
                Access: (MemoryAccess)w.Access,
                CachePolicy: (CachePolicy)w.CachePolicy,
                CacheLineBytes: w.CacheLineBytes);
        }

        return result;
    }

    private static OsResult TryCreateBufferOrRollback(
        OsResult allocResult,
        byte* cpuAddr,
        nuint dmaAddr,
        int size,
        string? heapName,
        out NativeBuffer? buffer)
    {
        buffer = null;
        if (!allocResult.IsOk)
        {
            return allocResult;
        }

        if (cpuAddr == null)
        {
            return OsResult.FromError(OsStatusCode.NoMemory, OsErrorDomain.Memory);
        }

        try
        {
            buffer = new NativeBuffer((nint)cpuAddr, dmaAddr, size, heapName);
            return OsResult.Ok;
        }
        catch
        {
            _ = NativeDma.Free(cpuAddr);
            throw;
        }
    }

    private static bool IsValidAlignment(int alignment)
        => alignment == 0 || (alignment > 0 && (alignment & (alignment - 1)) == 0);

    private static NativeMemoryWindow* GetNativeWindows(out uint count)
    {
        NativeMemoryTopology* topo = NativeDma.GetMemoryTopology();
        if (topo != null && topo->Windows != 0 && topo->WindowCount > 0)
        {
            count = topo->WindowCount;
            return (NativeMemoryWindow*)topo->Windows;
        }

        uint platCount = 0;
        NativeMemoryWindow* platWindows = NativePlatform.MemoryWindows(&platCount);
        if (platWindows != null && platCount > 0)
        {
            count = platCount;
            return platWindows;
        }

        count = 0;
        return null;
    }

    private static bool SpanContainedInRange(nuint winCpuBase, nuint winSize, nuint addr, nuint len)
    {
        if (winSize == 0 || len == 0 || addr < winCpuBase)
        {
            return false;
        }

        nuint offset = addr - winCpuBase;
        return offset <= winSize && len <= winSize - offset;
    }

    private struct AllocState(nuint size, nuint alignment)
    {
        public readonly nuint Size = size;
        public readonly nuint Alignment = alignment;
        public nint CpuAddr;
        public nuint DmaAddr;
    }

    private readonly struct RegisterHeapState(
        nuint cpuBase,
        nuint dmaBase,
        nuint size,
        ulong masterMask,
        byte preference)
    {
        public readonly nuint CpuBase = cpuBase;
        public readonly nuint DmaBase = dmaBase;
        public readonly nuint Size = size;
        public readonly ulong MasterMask = masterMask;
        public readonly byte Preference = preference;
    }
}
