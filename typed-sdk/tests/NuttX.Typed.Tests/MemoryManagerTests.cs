namespace NuttX.Typed.Tests;

internal static unsafe class MemoryManagerTests
{
    public static void RunAll(TestRunner runner)
    {
        runner.Run("MemoryManager", "TopologyAndHeapEnumeration", TestTopologyAndHeapEnumeration);
        runner.Run("MemoryManager", "AllocateFromHeapAndBufferLifecycle", TestAllocateFromHeapAndBufferLifecycle);
        runner.Run("MemoryManager", "AllocateInWindowCrossShardFallback", TestAllocateInWindowCrossShardFallback);
        runner.Run("MemoryManager", "AllocateByPolicy", TestAllocateByPolicy);
        runner.Run("MemoryManager", "DynamicHeapRegisterAndUnregister", TestDynamicHeapRegisterAndUnregister);
        runner.Run("MemoryManager", "ResolveRangeAccessAndCacheSync", TestResolveRangeAccessAndCacheSync);
        runner.Run("MemoryManager", "SurfaceWrapReadOnlyAndCpuMap", TestSurfaceWrapReadOnlyAndCpuMap);
        runner.Run("MemoryManager", "NativeBufferAlignOfLayoutParity", TestNativeBufferAlignOf);
        runner.Run("MemoryManager", "AllocateInWindowValidationAndCaseInsensitive", TestAllocateInWindowValidationAndCaseInsensitive);
        runner.Run("MemoryManager", "NativeBufferPinnedTryDisposeFailClosed", TestNativeBufferPinnedTryDisposeFailClosed);
        runner.Run("MemoryManager", "NativeBufferWrappedBySurfaceFailClosed", TestNativeBufferWrappedBySurfaceFailClosed);
        runner.Run("MemoryManager", "SpiAndI2cBufferDescriptorsValidation", TestSpiAndI2cBufferDescriptorsValidation);
    }

    private static void TestTopologyAndHeapEnumeration()
    {
        TestHostInterop.ResetFixture();

        Assert.Equal(32u, MemoryManager.CacheLineBytes, "CacheLineBytes");

        MemoryWindowInfo[] windows = MemoryManager.GetMemoryWindows();
        Assert.Equal(4, windows.Length, "Window count");
        Assert.True(windows.Any(w => w.Name == "AXI_SRAM" && w.Size == 128u * 1024u), "AXI_SRAM window");
        Assert.True(windows.Any(w => w.Name == "D2_SRAM12" && w.Size == 64u * 1024u), "D2_SRAM12 window");
        Assert.True(windows.Any(w => w.Name == "SDRAM" && w.Size == 256u * 1024u && w.DmaBase != w.CpuBase), "SDRAM window");
        Assert.True(windows.Any(w => w.Name == "FLASH_RO" && w.Access == MemoryAccess.Read), "FLASH_RO window");

        MemoryHeapInfo[] heaps = MemoryManager.GetHeaps();
        Assert.Equal(3, heaps.Length, "Initial heap count (SDRAM unmounted)");
        Assert.True(heaps.Any(h => h.Name == "AXI_SRAM"), "AXI_SRAM heap");
        Assert.True(heaps.Any(h => h.Name == "D2_SRAM12"), "D2_SRAM12 shard 0 heap");
        Assert.True(heaps.Any(h => h.Name == "D2_SRAM12_1"), "D2_SRAM12_1 shard 1 heap");
    }

    private static void TestAllocateFromHeapAndBufferLifecycle()
    {
        TestHostInterop.ResetFixture();

        using NativeBuffer buf = MemoryManager.AllocateFromHeap("AXI_SRAM", 4096, alignment: 64);
        Assert.False(buf.IsDisposed, "Buffer active");
        Assert.Equal(4096, buf.Length, "Buffer length");
        Assert.Equal("AXI_SRAM", buf.HeapName, "HeapName");
        Assert.True(((nuint)buf.CpuAddress % 64u) == 0u, "64B alignment");
        Assert.Equal((nuint)buf.CpuAddress, buf.DmaAddress, "AXI_SRAM 1:1 DMA mapping");

        Span<byte> span = buf.AsSpan();
        span[0] = 0x5A;
        span[4095] = 0xA5;
        Assert.Equal((byte)0x5A, buf.AsReadOnlySpan()[0], "First byte");
        Assert.Equal((byte)0xA5, buf.AsReadOnlySpan()[4095], "Last byte");

        buf.Dispose();
        Assert.True(buf.IsDisposed, "Buffer disposed");
        buf.Dispose(); // Idempotent double-dispose
        Assert.Throws<ObjectDisposedException>(() => _ = buf.AsSpan(), "AsSpan after Dispose");
    }

    private static void TestAllocateInWindowCrossShardFallback()
    {
        TestHostInterop.ResetFixture();

        // D2_SRAM12 is 64KB split into two 32KB shards (D2_SRAM12 and D2_SRAM12_1).
        // Two 24KB allocations cannot fit in a single 32KB shard, proving cross-shard fallback.
        using NativeBuffer b1 = MemoryManager.AllocateInWindow("D2_SRAM12", 24 * 1024, alignment: 32);
        using NativeBuffer b2 = MemoryManager.AllocateInWindow("D2_SRAM12", 24 * 1024, alignment: 32);

        Assert.NotEqual(b1.HeapName, b2.HeapName, "Second allocation must fall back to the other shard");
        Assert.True(
            (b1.HeapName == "D2_SRAM12" && b2.HeapName == "D2_SRAM12_1") ||
            (b1.HeapName == "D2_SRAM12_1" && b2.HeapName == "D2_SRAM12"),
            $"Unexpected shard pair: {b1.HeapName}, {b2.HeapName}");

        // A third 24KB allocation must fail with NoMemory.
        OsResult oom = MemoryManager.TryAllocateInWindow("D2_SRAM12", 24 * 1024, out NativeBuffer? b3);
        Assert.Equal(OsStatusCode.NoMemory, oom.Code, "Exhausted window must return NoMemory");
        Assert.Null(b3, "Failed allocation must output null");
    }

    private static void TestAllocateByPolicy()
    {
        TestHostInterop.ResetFixture();

        using NativeBuffer fast = MemoryManager.Allocate(1024, MemoryAllocPolicy.Fast, dmaMasterId: 0, alignment: 32);
        Assert.True(fast.CpuAddress != 0, "Policy Fast cpu address");
        Assert.True(fast.DmaAddress != 0, "Policy Fast dma address");

        using NativeBuffer large = MemoryManager.Allocate(2048, MemoryAllocPolicy.Large, dmaMasterId: 0, alignment: 32);
        Assert.True(large.CpuAddress != 0, "Policy Large cpu address");
    }

    private static void TestDynamicHeapRegisterAndUnregister()
    {
        TestHostInterop.ResetFixture();

        nuint sdramCpu = 0;
        nuint sdramDma = 0;
        uint sdramSize = 0;
        TestHostInterop.GetSdramRegion(&sdramCpu, &sdramDma, &sdramSize);
        Assert.True(sdramCpu != 0 && sdramSize == 256u * 1024u, "SDRAM region");
        Assert.NotEqual(sdramCpu, sdramDma, "SDRAM has distinct DMA base");

        // Before mounting, AllocateInWindow("SDRAM") must return NotFound.
        OsResult beforeMount = MemoryManager.TryAllocateInWindow("SDRAM", 1024, out _);
        Assert.Equal(OsStatusCode.NotFound, beforeMount.Code, "Unmounted SDRAM window returns NotFound");

        MemoryManager.RegisterHeap("sdram_heap", sdramCpu, sdramSize, MemoryHeapTier.ExternalBulk, sdramDma);
        Assert.Equal(4, MemoryManager.HeapCount, "HeapCount after RegisterHeap");

        using (NativeBuffer buf = MemoryManager.AllocateFromHeap("sdram_heap", 16 * 1024, alignment: 64))
        {
            Assert.Equal("sdram_heap", buf.HeapName, "Allocated from sdram_heap");
            nuint expectedDma = sdramDma + ((nuint)buf.CpuAddress - sdramCpu);
            Assert.Equal(expectedDma, buf.DmaAddress, "SDRAM DMA address translation");

            // Cannot unregister heap while allocations are live.
            OsResult busy = MemoryManager.TryUnregisterHeap("sdram_heap");
            Assert.Equal(OsStatusCode.Busy, busy.Code, "UnregisterHeap while in use must return Busy");
        }

        // Now unregister succeeds.
        MemoryManager.UnregisterHeap("sdram_heap");
        Assert.Equal(3, MemoryManager.HeapCount, "HeapCount restored after UnregisterHeap");
    }

    private static void TestResolveRangeAccessAndCacheSync()
    {
        TestHostInterop.ResetFixture();

        using NativeBuffer buf = MemoryManager.AllocateFromHeap("AXI_SRAM", 256, alignment: 32);

        DmaRangeInfo info = MemoryManager.ResolveRange(buf.CpuAddress, 256, masterId: 0);
        Assert.Equal(buf.DmaAddress, info.DmaAddress, "ResolveRange DMA address");
        Assert.True(info.IsCacheable, "AXI_SRAM is WriteBack cacheable");
        Assert.Equal((ushort)32, info.CacheLineBytes, "AXI_SRAM cache line bytes");
        Assert.Equal("AXI_SRAM", info.WindowName, "ResolveRange window name");

        Assert.Equal(OsStatusCode.Ok, MemoryManager.CheckCpuAccess(buf.CpuAddress, 256, MemoryAccess.ReadWrite).Code, "RW access on AXI_SRAM");

        nuint roCpu = 0;
        uint roSize = 0;
        TestHostInterop.GetRoRegion(&roCpu, &roSize);
        Assert.Equal(OsStatusCode.Ok, MemoryManager.CheckCpuAccess((nint)roCpu, 64, MemoryAccess.Read).Code, "Read on FLASH_RO");
        Assert.Equal(OsStatusCode.PermissionDenied, MemoryManager.CheckCpuAccess((nint)roCpu, 64, MemoryAccess.Write).Code, "Write on FLASH_RO denied");

        uint c0 = 0, i0 = 0, ci0 = 0;
        TestHostInterop.GetCacheStats(&c0, &i0, &ci0);

        MemoryManager.SyncRange(buf.CpuAddress, 256, DmaSyncOp.Clean);
        MemoryManager.SyncRange(buf.CpuAddress, 256, DmaSyncOp.Invalidate);
        MemoryManager.SyncRange(buf.CpuAddress, 256, DmaSyncOp.CleanInvalidate);

        uint c1 = 0, i1 = 0, ci1 = 0;
        TestHostInterop.GetCacheStats(&c1, &i1, &ci1);
        Assert.True(c1 > c0, "Cache clean callback invoked");
        Assert.True(i1 > i0, "Cache invalidate callback invoked");
        Assert.True(ci1 > ci0, "Cache clean+invalidate callback invoked");
    }

    private static void TestSurfaceWrapReadOnlyAndCpuMap()
    {
        TestHostInterop.ResetFixture();

        nuint roCpu = 0;
        uint roSize = 0;
        TestHostInterop.GetRoRegion(&roCpu, &roSize);

        var spec = new OsSurfaceSpec(16, 16, PixelFormat.Argb8888);
        using OsSurface roSurf = OsSurface.WrapReadOnly((nint)roCpu, (int)roSize, spec);
        Assert.Equal(SurfaceOwnership.WrappedReadOnly, roSurf.Ownership, "RO ownership");
        Assert.Equal(SurfaceDomain.Clean, roSurf.Domain, "FLASH_RO surface is permanently Clean");
        Assert.Equal((ushort)16, roSurf.Width, "RO surface width");
        Assert.Equal((ushort)16, roSurf.Height, "RO surface height");
        Assert.Equal(64u, roSurf.StrideBytes, "RO surface stride");

        // Writing via MapCpu on a read-only surface must fail.
        OsResult rwFail = roSurf.TryMapCpu(SurfaceMapMode.ReadWrite, out _);
        Assert.True(rwFail.IsFailed, "MapCpu RW on RO surface must fail");

        using (SurfaceCpuMap roMap = roSurf.MapCpuReadOnly())
        {
            Assert.True(roSurf.IsMapped, "IsMapped while mapped");
            Assert.True(roMap.IsReadOnly, "RO map flag");
            ReadOnlySpan<byte> pixels = roMap.AsReadOnlySpan();
            Assert.Equal((byte)0, pixels[0], "FLASH_RO pattern[0]");
            Assert.Equal((byte)1, pixels[1], "FLASH_RO pattern[1]");

            // Double map while already mapped must fail with Busy.
            OsResult nested = roSurf.TryMapCpuReadOnly(out _);
            Assert.Equal(OsStatusCode.Busy, nested.Code, "Nested map returns Busy");
        }

        Assert.False(roSurf.IsMapped, "IsMapped false after unmap");

        // Also test writable surface MapCpuRect on a GFX2D-allocated surface.
        using Gfx2dDevice gfx = Gfx2dDevice.OpenAlias("gfx0");
        using OsSurface rwSurf = gfx.AllocateSurface(new OsSurfaceSpec(16, 16, PixelFormat.Argb8888), MemoryAllocPolicy.Fast);
        using (SurfaceCpuMap rectMap = rwSurf.MapCpuRect(new OsRect(0, 4, 16, 4)))
        {
            Assert.True(rwSurf.IsMapped, "RW surface mapped via MapCpuRect");
            Assert.False(rectMap.IsReadOnly, "MapCpuRect is writable");
            rectMap.AsSpan().Slice(4 * (int)rectMap.StrideBytes, (int)rectMap.StrideBytes).Fill(0xCC);
        }

        Assert.False(rwSurf.IsMapped, "RW surface unmapped after MapCpuRect");
    }

    private static void TestNativeBufferAlignOf()
    {
        TestHostInterop.ResetFixture();

        // Confirm AlignOf<T> derives true CLR alignment instead of degrading to 1 under LayoutKind.Auto.
        Assert.Equal((nuint)1, NativeBuffer.AlignOf<byte>(), "AlignOf<byte>");
        Assert.Equal((nuint)2, NativeBuffer.AlignOf<ushort>(), "AlignOf<ushort>");
        Assert.Equal((nuint)4, NativeBuffer.AlignOf<uint>(), "AlignOf<uint>");
        Assert.Equal((nuint)8, NativeBuffer.AlignOf<ulong>(), "AlignOf<ulong>");

        using NativeBuffer buf = MemoryManager.AllocateFromHeap("AXI_SRAM", 64, alignment: 64);
        Span<ulong> u64Span = buf.AsSpan<ulong>();
        Assert.Equal(8, u64Span.Length, "AsSpan<ulong> length on 64B aligned buffer");
        u64Span[0] = 0x1122334455667788UL;
        Assert.Equal(0x55667788u, buf.AsSpan<uint>()[0], "AsSpan<uint> reads lower 32 bits");
    }

    private static void TestAllocateInWindowValidationAndCaseInsensitive()
    {
        TestHostInterop.ResetFixture();

        // Case-insensitive match: lowercase "d2_sram12" must hit "D2_SRAM12" window shards.
        OsResult ciRes = MemoryManager.TryAllocateInWindow("d2_sram12", 1024, out NativeBuffer? ciBuf, alignment: 32);
        Assert.Equal(OsStatusCode.Ok, ciRes.Code, "TryAllocateInWindow('d2_sram12') must succeed");
        Assert.NotNull(ciBuf, "Case-insensitive window buffer must not be null");
        using (NativeBuffer buf = ciBuf!)
        {
            Assert.True(
                buf.HeapName == "D2_SRAM12" || buf.HeapName == "D2_SRAM12_1",
                $"Expected D2_SRAM12 shard heap, got '{buf.HeapName}'");
        }

        // Read-only window must reject allocation with PermissionDenied.
        OsResult roRes = MemoryManager.TryAllocateInWindow("FLASH_RO", 64, out NativeBuffer? roBuf);
        Assert.Equal(OsStatusCode.PermissionDenied, roRes.Code, "TryAllocateInWindow('FLASH_RO') must return PermissionDenied");
        Assert.Null(roBuf, "Failed FLASH_RO allocation must output null");

        // Up-front power-of-two alignment check must return InvalidArgument BEFORE window lookup.
        OsResult badAlignRes = MemoryManager.TryAllocateInWindow("no_such_window", 64, out NativeBuffer? badAlignBuf, alignment: 3);
        Assert.Equal(OsStatusCode.InvalidArgument, badAlignRes.Code, "Non-power-of-two alignment must return InvalidArgument");
        Assert.Null(badAlignBuf, "Failed bad-alignment allocation must output null");

        // Contrast: valid alignment on missing window returns NotFound.
        OsResult missingRes = MemoryManager.TryAllocateInWindow("no_such_window", 64, out NativeBuffer? missingBuf, alignment: 32);
        Assert.Equal(OsStatusCode.NotFound, missingRes.Code, "Valid alignment on missing window must return NotFound");
        Assert.Null(missingBuf, "Failed missing-window allocation must output null");
    }

    private static void TestNativeBufferPinnedTryDisposeFailClosed()
    {
        TestHostInterop.ResetFixture();

        NativeBuffer buf = MemoryManager.AllocateFromHeap("AXI_SRAM", 256, alignment: 32);
        Assert.False(buf.IsDisposed, "Freshly allocated NativeBuffer must not be disposed");

        Assert.True(buf.TryPin(), "TryPin on live NativeBuffer must succeed");

        // Fail-Closed: pinned NativeBuffer must reject TryDispose with Busy and remain alive.
        OsResult busyRes = buf.TryDispose();
        Assert.Equal(OsStatusCode.Busy, busyRes.Code, "TryDispose while pinned must return Busy");
        Assert.False(buf.IsDisposed, "Pinned NativeBuffer must remain alive after Busy TryDispose");
        buf.AsSpan()[0] = 0x3C;
        Assert.Equal((byte)0x3C, buf.AsReadOnlySpan()[0], "Pinned NativeBuffer memory remains accessible");

        buf.Unpin();

        // Once unpinned, TryDispose succeeds and marks the buffer disposed.
        OsResult okRes = buf.TryDispose();
        Assert.Equal(OsStatusCode.Ok, okRes.Code, "TryDispose after Unpin must return Ok");
        Assert.True(buf.IsDisposed, "NativeBuffer must be disposed after Ok TryDispose");
        Assert.False(buf.TryPin(), "TryPin on disposed NativeBuffer must return false");
        Assert.Equal(OsStatusCode.Ok, buf.TryDispose().Code, "Post-dispose TryDispose must remain idempotent Ok");

        // Post-dispose throwing cache-sync methods must throw ObjectDisposedException.
        Assert.Throws<ObjectDisposedException>(() => buf.CleanCache(), "CleanCache on disposed NativeBuffer");
        Assert.Throws<ObjectDisposedException>(() => buf.InvalidateCache(), "InvalidateCache on disposed NativeBuffer");
        Assert.Throws<ObjectDisposedException>(() => buf.CleanInvalidateCache(), "CleanInvalidateCache on disposed NativeBuffer");

        // Concurrent Dispose() on a fresh buffer must wait for in-progress free so every caller observes IsDisposed == true.
        for (int iter = 0; iter < 16; iter++)
        {
            NativeBuffer racingBuf = MemoryManager.AllocateFromHeap("AXI_SRAM", 128, alignment: 32);
            using var barrier = new Barrier(4);
            bool[] observedDisposed = new bool[4];
            var threads = new Thread[4];
            for (int t = 0; t < 4; t++)
            {
                int idx = t;
                threads[t] = new Thread(() =>
                {
                    barrier.SignalAndWait();
                    racingBuf.Dispose();
                    observedDisposed[idx] = racingBuf.IsDisposed;
                });
                threads[t].Start();
            }

            foreach (Thread th in threads)
            {
                th.Join();
            }

            for (int t = 0; t < 4; t++)
            {
                Assert.True(observedDisposed[t], $"Concurrent NativeBuffer.Dispose caller {t} must observe IsDisposed == true");
            }
        }
    }

    private static void TestNativeBufferWrappedBySurfaceFailClosed()
    {
        TestHostInterop.ResetFixture();

        var spec = new OsSurfaceSpec(16, 16, PixelFormat.Argb8888);
        NativeBuffer buf = MemoryManager.AllocateFromHeap("AXI_SRAM", 16 * 16 * 4, alignment: 64);
        buf.AsSpan()[0] = 0x5A;
        buf.AsSpan()[1] = 0xA5;

        OsSurface surf = OsSurface.WrapReadOnly(buf, spec);
        Assert.Equal(SurfaceOwnership.WrappedReadOnly, surf.Ownership, "Wrapped buffer surface ownership");
        Assert.False(buf.IsDisposed, "Wrapped NativeBuffer must remain alive");

        // Fail-Closed: while OsSurface wraps buf, buf.TryDispose() MUST return Busy and stay alive.
        OsResult busyRes = buf.TryDispose();
        Assert.Equal(OsStatusCode.Busy, busyRes.Code, "buf.TryDispose while wrapped by OsSurface must return Busy");
        Assert.False(buf.IsDisposed, "NativeBuffer must remain alive after Busy TryDispose");

        using (SurfaceCpuMap map = surf.MapCpuReadOnly())
        {
            ReadOnlySpan<byte> pixels = map.AsReadOnlySpan();
            Assert.Equal((byte)0x5A, pixels[0], "Wrapped pixel[0] intact while pinned");
            Assert.Equal((byte)0xA5, pixels[1], "Wrapped pixel[1] intact while pinned");
        }

        // Releasing OsSurface unpins the underlying NativeBuffer.
        OsResult surfDisposeRes = surf.TryDispose();
        Assert.Equal(OsStatusCode.Ok, surfDisposeRes.Code, "OsSurface.TryDispose must return Ok");
        Assert.True(surf.IsDisposed, "OsSurface must be disposed");

        // Post-dispose throwing MapCpu* methods must throw ObjectDisposedException.
        Assert.Throws<ObjectDisposedException>(() => surf.MapCpu(), "MapCpu on disposed OsSurface");
        Assert.Throws<ObjectDisposedException>(() => surf.MapCpuRect(new OsRect(0, 0, 4, 4)), "MapCpuRect on disposed OsSurface");
        Assert.Throws<ObjectDisposedException>(() => surf.MapCpuReadOnly(), "MapCpuReadOnly on disposed OsSurface");

        // Once OsSurface is released, buf.TryDispose() succeeds cleanly.
        OsResult okRes = buf.TryDispose();
        Assert.Equal(OsStatusCode.Ok, okRes.Code, "buf.TryDispose after OsSurface release must return Ok");
        Assert.True(buf.IsDisposed, "NativeBuffer must be disposed after Ok TryDispose");
        Assert.Equal(OsStatusCode.Ok, buf.TryDispose().Code, "Post-dispose buf.TryDispose must remain idempotent Ok");
    }

    private static void TestSpiAndI2cBufferDescriptorsValidation()
    {
        TestHostInterop.ResetFixture();

        using NativeBuffer txBuf = MemoryManager.AllocateFromHeap("AXI_SRAM", 128, alignment: 32);
        using NativeBuffer rxBuf = MemoryManager.AllocateFromHeap("AXI_SRAM", 128, alignment: 32);

        SpiBufferSegment spiSeg = SpiBufferSegment.FromBuffers(txBuf, rxBuf, 64, keepCsActive: true);
        Assert.True(ReferenceEquals(txBuf, spiSeg.TxBuffer), "SpiBufferSegment.TxBuffer");
        Assert.True(ReferenceEquals(rxBuf, spiSeg.RxBuffer), "SpiBufferSegment.RxBuffer");
        Assert.Equal(64, spiSeg.Length, "SpiBufferSegment.Length");
        Assert.True(spiSeg.KeepCsActive, "SpiBufferSegment.KeepCsActive");
        string spiStr = spiSeg.ToString();
        Assert.True(spiStr.Contains("Len=64", StringComparison.Ordinal) && spiStr.Contains("KeepCs=True", StringComparison.Ordinal),
            $"SpiBufferSegment.ToString(): {spiStr}");

        SpiBufferSegment txOnly = SpiBufferSegment.TxOnly(txBuf, 32);
        Assert.Equal(32, txOnly.Length, "SpiBufferSegment.TxOnly length");
        Assert.Null(txOnly.RxBuffer, "SpiBufferSegment.TxOnly RxBuffer is null");

        SpiBufferSegment rxOnly = SpiBufferSegment.RxOnly(rxBuf);
        Assert.Equal(128, rxOnly.Length, "SpiBufferSegment.RxOnly default length");
        Assert.Null(rxOnly.TxBuffer, "SpiBufferSegment.RxOnly TxBuffer is null");

        Assert.Throws<ArgumentException>(() => _ = SpiBufferSegment.FromBuffers(null, null, 16), "SpiBufferSegment both null");
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = SpiBufferSegment.FromBuffers(txBuf, rxBuf, -1), "SpiBufferSegment negative length");
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = SpiBufferSegment.FromBuffers(txBuf, rxBuf, 256), "SpiBufferSegment overflow length");

        I2cBufferMessage i2cWrite = I2cBufferMessage.Write(txBuf, 48, I2cMessageFlags.NoStart);
        Assert.True(ReferenceEquals(txBuf, i2cWrite.Buffer), "I2cBufferMessage.Write Buffer");
        Assert.Equal(I2cMessageDirection.Write, i2cWrite.Direction, "I2cBufferMessage.Write Direction");
        Assert.Equal(48, i2cWrite.Length, "I2cBufferMessage.Write Length");
        Assert.Equal(I2cMessageFlags.NoStart, i2cWrite.Flags, "I2cBufferMessage.Write Flags");
        string i2cWriteStr = i2cWrite.ToString();
        Assert.True(i2cWriteStr.Contains("Dir=Write", StringComparison.Ordinal) && i2cWriteStr.Contains("Len=48", StringComparison.Ordinal),
            $"I2cBufferMessage.Write ToString(): {i2cWriteStr}");

        I2cBufferMessage i2cRead = I2cBufferMessage.Read(rxBuf);
        Assert.True(ReferenceEquals(rxBuf, i2cRead.Buffer), "I2cBufferMessage.Read Buffer");
        Assert.Equal(I2cMessageDirection.Read, i2cRead.Direction, "I2cBufferMessage.Read Direction");
        Assert.Equal(128, i2cRead.Length, "I2cBufferMessage.Read default Length");
        Assert.Equal(I2cMessageFlags.None, i2cRead.Flags, "I2cBufferMessage.Read default Flags");
        string i2cReadStr = i2cRead.ToString();
        Assert.True(i2cReadStr.Contains("Dir=Read", StringComparison.Ordinal) && i2cReadStr.Contains("Len=128", StringComparison.Ordinal),
            $"I2cBufferMessage.Read ToString(): {i2cReadStr}");

        Assert.Throws<ArgumentNullException>(() => _ = I2cBufferMessage.Write(null!), "I2cBufferMessage.Write null");
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = I2cBufferMessage.Write(txBuf, -1), "I2cBufferMessage negative length");
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = I2cBufferMessage.Read(rxBuf, 256), "I2cBufferMessage overflow length");

        // Verify unsafe raw-pointer NativeBuffer factories were deleted (Delete-First).
        Assert.Null(typeof(SpiTransferSegment).GetMethod("FromBuffers"), "SpiTransferSegment.FromBuffers must not exist");
        Assert.Null(typeof(I2cMessage).GetMethod("FromBuffer"), "I2cMessage.FromBuffer must not exist");
        bool hasUnsafeI2cNativeBufferFactory = typeof(I2cMessage)
            .GetMethods()
            .Any(m => (m.Name == "Write" || m.Name == "Read")
                      && m.GetParameters().Any(p => p.ParameterType == typeof(NativeBuffer)));
        Assert.False(hasUnsafeI2cNativeBufferFactory, "I2cMessage.Write/Read must not accept NativeBuffer");
    }
}
