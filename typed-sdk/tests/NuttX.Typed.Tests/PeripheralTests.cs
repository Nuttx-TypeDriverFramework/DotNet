using System.Buffers.Binary;
using System.Text;

namespace NuttX.Typed.Tests;

internal static unsafe class PeripheralTests
{
    public static void RunAll(TestRunner runner)
    {
        runner.Run("Peripheral", "GpioReadWriteToggleAndEdge", TestGpio);
        runner.Run("Peripheral", "UartConfigureSendAndRead", TestUart);
        runner.Run("Peripheral", "CrcOneShotAndStreamingIeee32", TestCrc);
        runner.Run("Peripheral", "RngFillAndScalarReads", TestRng);
        runner.Run("Peripheral", "RngDisposedFillStillZeroesBuffer", TestRngDisposedFillStillZeroesBuffer);
        runner.Run("Peripheral", "TimerPeriodicCounterAndWaitset", TestTimer);
        runner.Run("Peripheral", "RtcCalendarBackupCalibAndAlarm", TestRtc);
        runner.Run("Peripheral", "DisplayPresentFailClosedAndInverseDispose", TestDisplayInverseDispose);
        runner.Run("Peripheral", "DisplayFailClosedWhileFramebufferMapped", TestDisplayFailClosedWhileFramebufferMapped);
        runner.Run("Peripheral", "DisplayMappedFailClosedPreservesOtherFramebuffers", TestDisplayMappedFailClosedPreservesOtherFramebuffers);
        runner.Run("Peripheral", "OsSurfaceConcurrentReadsMapAndDispose", TestOsSurfaceConcurrentAccessAndDispose);
        runner.Run("Peripheral", "SurfaceCpuMapConcurrentIdempotentTryDispose", TestSurfaceCpuMapConcurrentTryDispose);
        runner.Run("Peripheral", "Gfx2dFillAndBlitPixelVerification", TestGfx2d);
        runner.Run("Peripheral", "DisplayWrappedBufferAndInFlightPinFailClosed", TestDisplayWrappedBufferAndInFlightPinFailClosed);
        runner.Run("Peripheral", "DisplayInFlightPinFailClosedPreservesOtherFramebuffers", TestDisplayInFlightPinFailClosedPreservesOtherFramebuffers);
        runner.Run("Peripheral", "OsSurfaceInFlightPinBlocksMapAndUnmap", TestOsSurfaceInFlightPinBlocksMapAndUnmap);
        runner.Run("Peripheral", "SurfaceAndCpuMapDisposeDrainsInFlightPin", TestSurfaceAndCpuMapDisposeDrainsInFlightPin);
    }

    private static void TestGpio()
    {
        TestHostInterop.ResetFixture();

        using GpioDevice led = GpioDevice.OpenAlias("led0");
        GpioInfo info = led.GetInfo();
        Assert.Equal(GpioDirection.Output, info.Direction, "led0 direction");
        Assert.False(info.ActiveLow, "led0 active_low");

        Assert.Equal(GpioLevel.Inactive, led.Read(), "led0 initial inactive");
        led.Write(GpioLevel.Active);
        Assert.Equal(GpioLevel.Active, led.Read(), "led0 after Write(Active)");
        led.Toggle();
        Assert.Equal(GpioLevel.Inactive, led.Read(), "led0 after Toggle");

        using GpioDevice btn = GpioDevice.OpenAlias("btn0");
        Task.Run(() =>
        {
            Thread.Sleep(25);
            TestHostInterop.GpioBtnEdge(rising: 1u);
        });

        GpioEvent ev = btn.WaitEdge(GpioEdge.Activate, OsDeadline.AfterMilliseconds(1000));
        Assert.Equal(GpioEdge.Activate, ev.Edge, "btn0 edge");
        Assert.Equal(GpioLevel.Active, ev.Level, "btn0 level");
        Assert.True(btn.GetState().EdgeCount >= 1u, "btn0 edge count incremented");
    }

    private static void TestUart()
    {
        TestHostInterop.ResetFixture();

        using UartDevice uart = UartDevice.OpenAlias("console");
        UartInfo info = uart.GetInfo();
        Assert.Equal(115200u, info.InitialLine.BaudRate, "Initial baud rate");
        Assert.Equal(256u, info.RxRingBytes, "RX ring bytes");
        Assert.True(info.RxEnabled, "RX enabled");

        uart.Configure(new UartLineConfig(921600u, 8, UartParity.None, 2));
        Assert.Equal(921600u, uart.GetState().ActualLine.BaudRate, "Configured baud rate");

        byte[] tx = Encoding.ASCII.GetBytes("Hello NuttX.Typed!");
        int sent = uart.Send(tx, OsDeadline.AfterMilliseconds(500));
        Assert.Equal(tx.Length, sent, "UART bytes sent");

        byte[] captured = new byte[64];
        uint capLen;
        fixed (byte* p = captured)
        {
            capLen = TestHostInterop.UartTakeTx(p, (uint)captured.Length);
        }

        Assert.Equal((uint)tx.Length, capLen, "Captured TX length");
        Assert.Equal("Hello NuttX.Typed!", Encoding.ASCII.GetString(captured, 0, (int)capLen), "Captured TX bytes");

        byte[] rx = Encoding.ASCII.GetBytes("ACK-OK");
        fixed (byte* p = rx)
        {
            TestHostInterop.UartInjectRx(p, (uint)rx.Length);
        }

        Span<byte> rxBuf = stackalloc byte[32];
        UartRxInfo rxInfo = uart.Read(rxBuf, OsDeadline.AfterMilliseconds(500));
        Assert.Equal((uint)rx.Length, rxInfo.BytesRead, "UART RX bytes");
        Assert.Equal("ACK-OK", Encoding.ASCII.GetString(rxBuf[..(int)rxInfo.BytesRead]), "UART RX payload");
    }

    private static void TestCrc()
    {
        TestHostInterop.ResetFixture();

        using CrcDevice crc = CrcDevice.OpenAlias("crc0");
        CrcInfo info = crc.GetInfo();
        Assert.True(info.SupportsWidth(32), "Supports CRC-32");
        Assert.True(info.SupportsWidth(16), "Supports CRC-16");

        // Canonical IEEE 802.3 CRC-32 check value for ASCII "123456789" is 0xCBF43926.
        byte[] testVec = Encoding.ASCII.GetBytes("123456789");
        uint oneShot = crc.Compute(CrcPreset.Crc32Ieee, testVec);
        Assert.Equal(0xCBF43926u, oneShot, "CRC-32 IEEE one-shot check value");

        CrcStream stream = crc.CreateStream(CrcPreset.Crc32Ieee);
        stream.Update(testVec.AsSpan(0, 4));
        stream.Update(testVec.AsSpan(4));
        Assert.Equal(9UL, stream.BytesProcessed, "Stream bytes processed");
        Assert.Equal(0xCBF43926u, stream.Finish(), "CRC-32 IEEE streaming check value");

        stream.Reset();
        Assert.Equal(0UL, stream.BytesProcessed, "Stream bytes reset");
        stream.Update(testVec);
        Assert.Equal(0xCBF43926u, stream.Finish(), "CRC-32 IEEE after stream Reset");

        CrcState st = crc.GetState();
        Assert.True(st.TotalBytes >= 27UL, $"CRC total bytes >= 27, got {st.TotalBytes}");
    }

    private static void TestRng()
    {
        TestHostInterop.ResetFixture();

        using RngDevice rng = RngDevice.OpenAlias("rng0");
        RngInfo info = rng.GetInfo();
        Assert.Equal(4u, info.WordBytes, "RNG word bytes");

        uint u1 = rng.ReadUInt32();
        uint u2 = rng.ReadUInt32();
        Assert.NotEqual(0u, u1, "RNG u32 non-zero");
        Assert.NotEqual(u1, u2, "Consecutive RNG u32 distinct");

        ulong ul1 = rng.ReadUInt64();
        ulong ul2 = rng.ReadUInt64();
        Assert.NotEqual(ul1, ul2, "Consecutive RNG u64 distinct");

        byte[] buf = new byte[128];
        rng.Fill(buf);
        Assert.True(buf.Any(b => b != 0), "RNG Fill produced non-zero entropy");

        RngState st = rng.GetState();
        Assert.Equal(4UL + 4UL + 8UL + 8UL + 128UL, st.TotalBytes, "RNG TotalBytes accounting");
    }

    private static void TestRngDisposedFillStillZeroesBuffer()
    {
        TestHostInterop.ResetFixture();

        RngDevice rng = RngDevice.OpenAlias("rng0");
        rng.Dispose();
        Assert.True(rng.IsDisposed, "RNG must be disposed");

        byte[] buf = new byte[64];
        Array.Fill(buf, (byte)0xA5);

        Assert.Throws<ObjectDisposedException>(
            () => rng.Fill(buf),
            "Disposed RngDevice.Fill(Span<byte>) must throw ObjectDisposedException");

        for (int i = 0; i < buf.Length; i++)
        {
            Assert.Equal((byte)0, buf[i], $"Disposed RngDevice.Fill must zeroize byte[{i}]");
        }

        Array.Fill(buf, (byte)0x5A);
        Assert.Throws<ObjectDisposedException>(
            () => rng.Fill(buf, OsDeadline.Immediate),
            "Disposed RngDevice.Fill(Span<byte>, OsDeadline) must throw ObjectDisposedException");

        for (int i = 0; i < buf.Length; i++)
        {
            Assert.Equal((byte)0, buf[i], $"Disposed RngDevice.Fill(deadline) must zeroize byte[{i}]");
        }
    }

    private static void TestTimer()
    {
        TestHostInterop.ResetFixture();

        using TimerDevice tim = TimerDevice.OpenAlias("tim0");
        TimerInfo info = tim.GetInfo();
        Assert.Equal(1_000_000u, info.TickHz, "Timer tick_hz");
        Assert.True(info.PeriodMutable, "Timer period_mutable");

        tim.StartPeriodic(2_000_000UL);
        var (t1, ns1) = tim.GetCounter();
        var (t2, ns2) = tim.GetCounter();
        Assert.True(t2 > t1 && ns2 > ns1, $"Timer counter advances ({t1}->{t2})");

        tim.SetPeriodNs(5_000_000UL);
        Assert.Equal(5_000_000UL, tim.GetState().DesiredPeriodNs, "Updated period_ns");

        using var ws = new OsWaitset();
        using WaitsetBinding b = ws.Bind(tim, TimerEventMask.Expire, userKey: 555UL);
        TestHostInterop.TimerFireExpire(oneshotStop: 0u);

        Span<WaitsetEvent> evs = stackalloc WaitsetEvent[2];
        int cnt = ws.Wait(evs, OsDeadline.AfterMilliseconds(500));
        Assert.Equal(1, cnt, "Timer expire event delivered to waitset");
        Assert.Equal(555UL, evs[0].UserKey, "Timer event UserKey");
        Assert.Equal(OsFamilyKind.Timer, evs[0].Family, "Timer event Family");

        tim.Stop();
        Assert.False(tim.GetState().Running, "Timer stopped");
    }

    private static void TestRtc()
    {
        TestHostInterop.ResetFixture();

        Assert.True(RtcDevice.IsLeapYear(2024), "2024 leap year");
        Assert.False(RtcDevice.IsLeapYear(2026), "2026 non-leap year");
        Assert.Equal((byte)29, RtcDevice.DaysInMonth(2024, 2), "Feb 2024 days");

        using RtcDevice rtc = RtcDevice.OpenAlias("rtc0");
        RtcInfo info = rtc.GetInfo();
        Assert.Equal((byte)2, info.AlarmCount, "RTC alarm count");
        Assert.Equal((byte)8, info.BackupRegCount, "RTC backup regs");

        var target = new RtcTime(2026, 12, 16, 14, 30, 45, 0, RtcDevice.GetWeekday(2026, 12, 16));
        Assert.True(target.IsValid(), "Target RtcTime valid");
        rtc.SetTime(target);
        RtcTime readBack = rtc.GetTime();
        Assert.Equal(target.Year, readBack.Year, "RTC Year");
        Assert.Equal(target.Hour, readBack.Hour, "RTC Hour");
        Assert.Equal(target.Minute, readBack.Minute, "RTC Minute");
        Assert.Equal(target.Second, readBack.Second, "RTC Second");

        var (unixSec, nsec) = target.ToUnix();
        RtcTime roundtrip = RtcTime.FromUnix(unixSec, nsec);
        Assert.Equal(target.Year, roundtrip.Year, "Unix roundtrip Year");
        Assert.Equal(target.Second, roundtrip.Second, "Unix roundtrip Second");

        rtc.WriteBackupRegister(3u, 0xDEADBEEFu);
        Assert.Equal(0xDEADBEEFu, rtc.ReadBackupRegister(3u), "RTC backup reg 3");

        rtc.SetCalibrationPpb(-1250);
        Assert.Equal(-1250, rtc.GetCalibrationPpb(), "RTC calibration ppb");

        var alarmTime = new RtcTime(2026, 12, 16, 14, 31, 0, 0, RtcDevice.GetWeekday(2026, 12, 16));
        rtc.SetAlarm(0, RtcAlarmConfig.OnceAt(alarmTime));

        using var ws = new OsWaitset();
        using WaitsetBinding b = ws.Bind(rtc, RtcEventMask.Alarm0, userKey: 888UL);
        TestHostInterop.RtcFireAlarm(0);

        Span<WaitsetEvent> evs = stackalloc WaitsetEvent[2];
        int cnt = ws.Wait(evs, OsDeadline.AfterMilliseconds(500));
        Assert.Equal(1, cnt, "RTC alarm event delivered to waitset");
        Assert.Equal(888UL, evs[0].UserKey, "RTC alarm UserKey");
        Assert.Equal(OsFamilyKind.Rtc, evs[0].Family, "RTC alarm Family");
    }

    private static void TestDisplayInverseDispose()
    {
        TestHostInterop.ResetFixture();

        DisplayDevice display = DisplayDevice.OpenAlias("disp0");
        DisplayInfo info = display.GetInfo();
        Assert.Equal((ushort)64, info.Width, "Display width");
        Assert.Equal((ushort)64, info.Height, "Display height");
        Assert.Equal(PixelFormat.Argb8888, info.DefaultFormat, "Display format");

        display.SetPower(DisplayPowerState.On);

        OsSurface fb = display.AllocateFramebuffer();
        Assert.Equal(SurfaceOwnership.DisplayManaged, fb.Ownership, "FB ownership");
        Assert.Equal((ushort)64, fb.Width, "FB width");
        Assert.Equal((ushort)64, fb.Height, "FB height");

        using (SurfaceCpuMap map = fb.MapCpu(SurfaceMapMode.WriteDiscard))
        {
            map.AsSpan().Fill(0x7F);
        }

        // Present Async puts fb on hardware scanout (pending -> reload -> front).
        display.Present(fb, DisplayPresentMode.Async);
        TestHostInterop.DisplayFireReloadDone();
        Assert.True(display.IsFramebufferInUse(fb), "FB must be in use on active scanout");

        // Fail-Closed check: attempting to dispose fb while actively scanning out MUST return Busy
        // and leave fb alive (never double-freeing unmanaged os_surface storage).
        OsResult busyRes = fb.TryDispose();
        Assert.Equal(OsStatusCode.Busy, busyRes.Code, "Fb.TryDispose while scanning must return Busy");
        Assert.False(fb.IsDisposed, "Fail-Closed: fb must remain alive after Busy");

        // Inverse-disposal protection: disposing DisplayDevice BEFORE fb must cleanly stop scanout,
        // free all tracked DisplayManaged framebuffers, and close the display without leak or error.
        display.Dispose();
        Assert.True(display.IsDisposed, "Display disposed");
        Assert.True(fb.IsDisposed, "Managed FB auto-released before display close");

        // Subsequent fb.Dispose() is safe and idempotent.
        fb.Dispose();
    }

    private static void TestDisplayFailClosedWhileFramebufferMapped()
    {
        TestHostInterop.ResetFixture();

        DisplayDevice display = DisplayDevice.OpenAlias("disp0");
        OsSurface fb = display.AllocateFramebuffer();
        Assert.Equal(SurfaceOwnership.DisplayManaged, fb.Ownership, "Managed FB ownership");

        SurfaceCpuMap map = fb.MapCpu();
        try
        {
            Assert.True(fb.IsMapped, "FB must be mapped");
            map.AsSpan()[0] = 0xAB;

            // Fail-Closed: display.TryClose must return Busy while any managed FB is CPU-mapped,
            // keeping both display and FB alive and healthy without leaking the FB.
            OsResult busyClose = display.TryClose(OsDeadline.Immediate);
            Assert.Equal(OsStatusCode.Busy, busyClose.Code, "TryClose while managed FB is mapped must return Busy");
            Assert.False(display.IsDisposed, "Display must remain open after Fail-Closed Busy");
            Assert.False(fb.IsDisposed, "Managed FB must remain alive after Fail-Closed Busy");
            Assert.True(fb.IsMapped, "Managed FB must remain mapped");
            Assert.Equal((ushort)64, display.GetInfo().Width, "Display remains usable after Fail-Closed Busy");
        }
        finally
        {
            map.Dispose();
        }

        Assert.False(fb.IsMapped, "FB unmapped after map.Dispose()");

        // Once CPU mapping is released, TryClose succeeds and automatically disposes the managed FB.
        OsResult okClose = display.TryClose(OsDeadline.Infinite);
        Assert.Equal(OsStatusCode.Ok, okClose.Code, "TryClose after unmap must return Ok");
        Assert.True(display.IsDisposed, "Display must be disposed after Ok TryClose");
        Assert.True(fb.IsDisposed, "Managed FB must be automatically disposed during display close");
    }

    private static void TestDisplayMappedFailClosedPreservesOtherFramebuffers()
    {
        TestHostInterop.ResetFixture();

        DisplayDevice display = DisplayDevice.OpenAlias("disp0");
        OsSurface fb1 = display.AllocateFramebuffer();
        OsSurface fb2 = display.AllocateFramebuffer();
        Assert.Equal(SurfaceOwnership.DisplayManaged, fb1.Ownership, "fb1 ownership");
        Assert.Equal(SurfaceOwnership.DisplayManaged, fb2.Ownership, "fb2 ownership");

        using (SurfaceCpuMap map = fb1.MapCpu())
        {
            Assert.True(fb1.IsMapped, "fb1 must be mapped");
            map.AsSpan()[0] = 0x5A;

            // Fail-Closed: display.TryClose must return Busy while fb1 is mapped,
            // with zero destructive side effects on sibling fb2 or display usability.
            OsResult busyRes = display.TryClose(OsDeadline.Immediate);
            Assert.Equal(OsStatusCode.Busy, busyRes.Code, "TryClose while fb1 is mapped must return Busy");
            Assert.False(display.IsDisposed, "Display must remain open after Busy TryClose");
            Assert.False(fb1.IsDisposed, "fb1 must remain alive after Busy TryClose");
            Assert.False(fb2.IsDisposed, "fb2 must NOT be destroyed by failed TryClose");
            Assert.Equal((ushort)64, display.GetInfo().Width, "display.GetInfo() must remain healthy");

            // Confirm sibling fb2 is genuinely intact and usable.
            using (SurfaceCpuMap map2 = fb2.MapCpu())
            {
                map2.AsSpan()[0] = 0xA5;
                Assert.Equal((byte)0xA5, map2.AsReadOnlySpan()[0], "fb2 remains mappable and intact");
            }
        }

        Assert.False(fb1.IsMapped, "fb1 unmapped after map.Dispose()");
        Assert.False(fb2.IsDisposed, "fb2 still alive prior to successful TryClose");

        OsResult okRes = display.TryClose(OsDeadline.Infinite);
        Assert.Equal(OsStatusCode.Ok, okRes.Code, "TryClose after unmap must return Ok");
        Assert.True(display.IsDisposed, "Display must be disposed after Ok TryClose");
        Assert.True(fb1.IsDisposed, "fb1 must be disposed after Ok TryClose");
        Assert.True(fb2.IsDisposed, "fb2 must be disposed after Ok TryClose");
    }

    private static void TestOsSurfaceConcurrentAccessAndDispose()
    {
        TestHostInterop.ResetFixture();

        using Gfx2dDevice gfx = Gfx2dDevice.OpenAlias("gfx0");
        var spec = new OsSurfaceSpec(16, 16, PixelFormat.Argb8888);

        const int Rounds = 20;
        for (int round = 0; round < Rounds; round++)
        {
            OsSurface surf = gfx.AllocateSurface(spec, MemoryAllocPolicy.Fast);
            var errors = new System.Collections.Concurrent.ConcurrentQueue<Exception>();
            using var startBarrier = new Barrier(6);

            Task[] tasks = new Task[6];

            // 2 property reader threads
            for (int r = 0; r < 2; r++)
            {
                tasks[r] = Task.Run(() =>
                {
                    try
                    {
                        startBarrier.SignalAndWait(TimeSpan.FromSeconds(5));
                        for (int i = 0; i < 64; i++)
                        {
                            try
                            {
                                ushort w = surf.Width;
                                ushort h = surf.Height;
                                uint stride = surf.StrideBytes;
                                uint size = surf.SizeBytes;
                                PixelFormat fmt = surf.Format;
                                _ = surf.IsMapped;
                                _ = surf.Domain;
                                Assert.Equal((ushort)16, w, "Concurrent surface Width");
                                Assert.Equal((ushort)16, h, "Concurrent surface Height");
                                Assert.Equal(64u, stride, "Concurrent surface StrideBytes");
                                Assert.Equal(1024u, size, "Concurrent surface SizeBytes");
                                Assert.Equal(PixelFormat.Argb8888, fmt, "Concurrent surface Format");
                            }
                            catch (ObjectDisposedException)
                            {
                                break;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        errors.Enqueue(ex);
                    }
                });
            }

            // 2 TryMapCpu / unmap threads
            for (int m = 2; m < 4; m++)
            {
                tasks[m] = Task.Run(() =>
                {
                    try
                    {
                        startBarrier.SignalAndWait(TimeSpan.FromSeconds(5));
                        for (int i = 0; i < 32; i++)
                        {
                            OsResult mapRes = surf.TryMapCpu(SurfaceMapMode.ReadWrite, out SurfaceCpuMap? map);
                            if (mapRes.IsOk)
                            {
                                Assert.NotNull(map, "Successful TryMapCpu must return non-null map");
                                using (SurfaceCpuMap activeMap = map!)
                                {
                                    activeMap.AsSpan()[0] = (byte)i;
                                }
                            }
                            else
                            {
                                Assert.True(
                                    mapRes.Code == OsStatusCode.Busy || mapRes.Code == OsStatusCode.InvalidArgument,
                                    $"Unexpected TryMapCpu code during race: {mapRes.Code}");
                                if (mapRes.Code == OsStatusCode.InvalidArgument)
                                {
                                    break;
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        errors.Enqueue(ex);
                    }
                });
            }

            // 2 TryDispose threads
            for (int d = 4; d < 6; d++)
            {
                tasks[d] = Task.Run(() =>
                {
                    try
                    {
                        startBarrier.SignalAndWait(TimeSpan.FromSeconds(5));
                        for (int i = 0; i < 32; i++)
                        {
                            OsResult dispRes = surf.TryDispose();
                            Assert.True(
                                dispRes.Code == OsStatusCode.Ok || dispRes.Code == OsStatusCode.Busy,
                                $"Unexpected TryDispose code during race: {dispRes.Code}");
                            if (dispRes.IsOk)
                            {
                                break;
                            }

                            Thread.Yield();
                        }
                    }
                    catch (Exception ex)
                    {
                        errors.Enqueue(ex);
                    }
                });
            }

            Assert.True(Task.WaitAll(tasks, TimeSpan.FromSeconds(10)), $"Round {round}: OsSurface race threads timed out");
            if (errors.TryDequeue(out Exception? firstErr))
            {
                throw new AssertionFailedException($"Round {round}: concurrent OsSurface error: {firstErr}");
            }

            Assert.Equal(OsStatusCode.Ok, surf.TryDispose().Code, $"Round {round}: final surf.TryDispose");
            Assert.True(surf.IsDisposed, $"Round {round}: surf must be disposed");
        }
    }

    private static void TestSurfaceCpuMapConcurrentTryDispose()
    {
        TestHostInterop.ResetFixture();

        using Gfx2dDevice gfx = Gfx2dDevice.OpenAlias("gfx0");
        using OsSurface surf = gfx.AllocateSurface(new OsSurfaceSpec(16, 16, PixelFormat.Argb8888), MemoryAllocPolicy.Fast);

        const int Rounds = 20;
        const int ThreadCount = 8;

        for (int round = 0; round < Rounds; round++)
        {
            SurfaceCpuMap map = surf.MapCpu();
            Assert.True(surf.IsMapped, $"Round {round}: surface mapped");

            var results = new OsResult[ThreadCount];
            var errors = new Exception?[ThreadCount];
            using var startBarrier = new Barrier(ThreadCount);

            Task[] tasks = new Task[ThreadCount];
            for (int t = 0; t < ThreadCount; t++)
            {
                int idx = t;
                tasks[t] = Task.Run(() =>
                {
                    try
                    {
                        startBarrier.SignalAndWait(TimeSpan.FromSeconds(5));
                        results[idx] = map.TryDispose();
                    }
                    catch (Exception ex)
                    {
                        errors[idx] = ex;
                    }
                });
            }

            Assert.True(Task.WaitAll(tasks, TimeSpan.FromSeconds(10)), $"Round {round}: concurrent SurfaceCpuMap.TryDispose timed out");

            for (int t = 0; t < ThreadCount; t++)
            {
                Assert.Null(errors[t], $"Round {round} thread {t} exception: {errors[t]}");
                Assert.Equal(OsStatusCode.Ok, results[t].Code, $"Round {round} thread {t} TryDispose must be idempotent Ok");
            }

            Assert.True(map.IsDisposed, $"Round {round}: map.IsDisposed");
            Assert.Equal((nint)0, map.Address, $"Round {round}: map.Address zeroed");
            Assert.False(surf.IsMapped, $"Round {round}: surface unmapped");
            Assert.Throws<ObjectDisposedException>(() => _ = map.AsSpan(), $"Round {round}: AsSpan after concurrent unmap");
        }
    }

    private static void TestGfx2d()
    {
        TestHostInterop.ResetFixture();

        using Gfx2dDevice gfx = Gfx2dDevice.OpenAlias("gfx0");
        Gfx2dInfo info = gfx.GetInfo();
        Assert.True(info.Capabilities.HasFlag(Gfx2dCapabilities.Fill | Gfx2dCapabilities.Blit), "GFX2D caps");

        var spec = new OsSurfaceSpec(16, 16, PixelFormat.Argb8888);
        using OsSurface src = gfx.AllocateSurface(spec, MemoryAllocPolicy.Fast);
        using OsSurface dst = gfx.AllocateSurface(spec, MemoryAllocPolicy.Fast);

        const uint SrcColor = 0xFF112233u;
        const uint DstBgColor = 0xFFAABBCCu;

        // Fill src with SrcColor, then submit a 2-op batch: Fill dst with DstBgColor + Blit 8x8 from src to (4,4).
        gfx.Fill(src, new OsRect(0, 0, 16, 16), SrcColor);

        ReadOnlySpan<Gfx2dCommand> batch =
        [
            Gfx2dCommand.Fill(dst, new OsRect(0, 0, 16, 16), DstBgColor),
            Gfx2dCommand.Blit(dst, 4, 4, src, new OsRect(0, 0, 8, 8))
        ];

        int completed = gfx.SubmitBatch(batch);
        Assert.Equal(2, completed, "Batch completed count");

        using (SurfaceCpuMap map = dst.MapCpuReadOnly())
        {
            ReadOnlySpan<byte> pixels = map.AsReadOnlySpan();
            int stride = checked((int)map.StrideBytes);
            uint pxOuter = BinaryPrimitives.ReadUInt32LittleEndian(pixels.Slice(0, 4));
            uint pxInner = BinaryPrimitives.ReadUInt32LittleEndian(pixels.Slice(4 * stride + 4 * 4, 4));
            Assert.Equal(DstBgColor, pxOuter, "Outer pixel (0,0) has DstBgColor");
            Assert.Equal(SrcColor, pxInner, "Blitted pixel (4,4) has SrcColor");
        }

        Gfx2dState st = gfx.GetState();
        Assert.Equal(3UL, st.OpCount, "Total GFX2D ops executed");
        Assert.Equal(2UL, st.BatchCount, "Total GFX2D batches executed");
    }

    private static void TestDisplayWrappedBufferAndInFlightPinFailClosed()
    {
        TestHostInterop.ResetFixture();

        // Part 1: Display WrapFramebuffer pins NativeBuffer; TryPinNativePointer holds in-flight pin on OsSurface.
        using (DisplayDevice display = DisplayDevice.OpenAlias("disp0"))
        {
            var fbSpec = new OsSurfaceSpec(64, 64, PixelFormat.Argb8888);
            NativeBuffer buf = MemoryManager.AllocateFromHeap("AXI_SRAM", 64 * 64 * 4, alignment: 64);

            OsSurface fb = display.WrapFramebuffer(buf, fbSpec);
            Assert.Equal(SurfaceOwnership.WrappedWritable, fb.Ownership, "Wrapped FB ownership");
            Assert.False(buf.IsDisposed, "Wrapped NativeBuffer alive");

            // Buffer cannot be disposed while wrapped by Display framebuffer.
            OsResult bufBusy = buf.TryDispose();
            Assert.Equal(OsStatusCode.Busy, bufBusy.Code, "buf.TryDispose while wrapped by Display FB must return Busy");
            Assert.False(buf.IsDisposed, "buf must remain alive while wrapped");

            // Pin native surface pointer (simulating in-flight native call): fb.TryDispose must fail-closed with Busy.
            Assert.True(fb.TryPinNativePointer(out nint nativePtr), "fb.TryPinNativePointer must succeed");
            Assert.True(nativePtr != 0, "Pinned native surface pointer must be non-zero");

            OsResult fbBusy = fb.TryDispose();
            Assert.Equal(OsStatusCode.Busy, fbBusy.Code, "fb.TryDispose while in-flight pinned must return Busy");
            Assert.False(fb.IsDisposed, "fb must remain alive while in-flight pinned");
            Assert.Equal(OsStatusCode.Busy, buf.TryDispose().Code, "buf must still return Busy while fb is alive");

            fb.UnpinNativePointer();

            // After unpinning native pointer, fb.TryDispose succeeds and releases NativeBuffer pin.
            OsResult fbOk = fb.TryDispose();
            Assert.Equal(OsStatusCode.Ok, fbOk.Code, "fb.TryDispose after UnpinNativePointer must return Ok");
            Assert.True(fb.IsDisposed, "fb must be disposed after Ok TryDispose");

            // Now buf.TryDispose succeeds cleanly.
            OsResult bufOk = buf.TryDispose();
            Assert.Equal(OsStatusCode.Ok, bufOk.Code, "buf.TryDispose after fb release must return Ok");
            Assert.True(buf.IsDisposed, "buf must be disposed after Ok TryDispose");
        }

        // Part 2: Gfx2dDevice.SubmitBatch with >8 commands (10 commands -> ArrayPool path) + per-pixel verification.
        using (Gfx2dDevice gfx = Gfx2dDevice.OpenAlias("gfx0"))
        {
            var spec = new OsSurfaceSpec(16, 16, PixelFormat.Argb8888);
            using OsSurface dst = gfx.AllocateSurface(spec, MemoryAllocPolicy.Fast);

            const uint BgColor = 0xFF102030u;
            uint[] rowColors =
            [
                0xFFAA0101u,
                0xFFAA0202u,
                0xFFAA0303u,
                0xFFAA0404u,
                0xFFAA0505u,
                0xFFAA0606u,
                0xFFAA0707u,
                0xFFAA0808u,
                0xFFAA0909u
            ];

            // 10 commands (> StackBatchLimit of 8) to exercise ArrayPool rental & pinning/unpinning.
            Gfx2dCommand[] commands = new Gfx2dCommand[10];
            commands[0] = Gfx2dCommand.Fill(dst, new OsRect(0, 0, 16, 16), BgColor);
            for (int i = 0; i < 9; i++)
            {
                commands[i + 1] = Gfx2dCommand.Fill(dst, new OsRect(0, (ushort)(i + 1), 16, 1), rowColors[i]);
            }

            int completed = gfx.SubmitBatch(commands);
            Assert.Equal(10, completed, "ArrayPool batch (10 commands) completed count");

            using (SurfaceCpuMap map = dst.MapCpuReadOnly())
            {
                ReadOnlySpan<byte> pixels = map.AsReadOnlySpan();
                int stride = checked((int)map.StrideBytes);
                for (int y = 0; y < 16; y++)
                {
                    uint expected = (y >= 1 && y <= 9) ? rowColors[y - 1] : BgColor;
                    for (int x = 0; x < 16; x++)
                    {
                        uint actual = BinaryPrimitives.ReadUInt32LittleEndian(pixels.Slice(y * stride + x * 4, 4));
                        Assert.Equal(expected, actual, $"Pixel ({x},{y}) mismatch in 10-op ArrayPool batch");
                    }
                }
            }
        }
    }

    private static void TestDisplayInFlightPinFailClosedPreservesOtherFramebuffers()
    {
        TestHostInterop.ResetFixture();

        DisplayDevice display = DisplayDevice.OpenAlias("disp0");
        display.SetPower(DisplayPowerState.On);

        OsSurface fb0 = display.AllocateFramebuffer();
        OsSurface fb1 = display.AllocateFramebuffer();

        // Present fb0 so it enters active hardware scanout (inUse == true).
        display.Present(fb0, DisplayPresentMode.Async);
        TestHostInterop.DisplayFireReloadDone();
        Assert.True(display.IsFramebufferInUse(fb0), "fb0 must be in use on active scanout");
        Assert.Equal(DisplayPowerState.On, display.GetState().Power, "Display power On before TryClose");

        // Simulate in-flight Gfx2d/Jpeg rendering holding a native pointer pin on fb1.
        Assert.True(fb1.TryPinNativePointer(out nint pinnedPtr), "fb1.TryPinNativePointer must succeed");
        Assert.True(pinnedPtr != 0, "fb1 pinned pointer must be non-zero");

        try
        {
            OsResult busyRes = display.TryClose(OsDeadline.Immediate);
            Assert.Equal(OsStatusCode.Busy, busyRes.Code, "display.TryClose while fb1 is pinned must return Busy");
            Assert.False(display.IsDisposed, "Display must remain open after Fail-Closed Busy");
            Assert.False(fb0.IsDisposed, "fb0 must remain alive when close fails due to fb1 pin");
            Assert.False(fb1.IsDisposed, "fb1 must remain alive while pinned");
            Assert.Equal(DisplayPowerState.On, display.GetState().Power, "Display must NOT be powered off on Fail-Closed Busy");
            Assert.True(display.IsFramebufferInUse(fb0), "fb0 must remain on active scanout");
        }
        finally
        {
            fb1.UnpinNativePointer();
        }

        // Once fb1 is unpinned, display.TryClose succeeds and cleanly releases both framebuffers.
        OsResult okRes = display.TryClose(OsDeadline.Infinite);
        Assert.Equal(OsStatusCode.Ok, okRes.Code, "display.TryClose after unpinning fb1 must return Ok");
        Assert.True(fb0.IsDisposed, "fb0 must be disposed after Ok TryClose");
        Assert.True(fb1.IsDisposed, "fb1 must be disposed after Ok TryClose");
        Assert.True(display.IsDisposed, "Display must be disposed after Ok TryClose");
    }

    private static void TestOsSurfaceInFlightPinBlocksMapAndUnmap()
    {
        TestHostInterop.ResetFixture();

        using Gfx2dDevice gfx = Gfx2dDevice.OpenAlias("gfx0");
        using OsSurface surf = gfx.AllocateSurface(new OsSurfaceSpec(16, 16, PixelFormat.Argb8888), MemoryAllocPolicy.Fast);

        // Part 1: While an in-flight native pointer pin is held, all CPU map variants must fail closed with Busy.
        Assert.True(surf.TryPinNativePointer(out nint pinnedPtr), "surf.TryPinNativePointer must succeed");
        Assert.True(pinnedPtr != 0, "Pinned surface pointer must be non-zero");
        try
        {
            OsResult fullRes = surf.TryMapCpu(SurfaceMapMode.ReadWrite, out SurfaceCpuMap? fullMap);
            Assert.Equal(OsStatusCode.Busy, fullRes.Code, "TryMapCpu while pinned must return Busy");
            Assert.Null(fullMap, "Rejected TryMapCpu must output null map");

            OsResult rectRes = surf.TryMapCpuRect(new OsRect(0, 0, 8, 8), out SurfaceCpuMap? rectMap);
            Assert.Equal(OsStatusCode.Busy, rectRes.Code, "TryMapCpuRect while pinned must return Busy");
            Assert.Null(rectMap, "Rejected TryMapCpuRect must output null map");

            OsResult roRes = surf.TryMapCpuReadOnly(out SurfaceCpuMap? roMap);
            Assert.Equal(OsStatusCode.Busy, roRes.Code, "TryMapCpuReadOnly while pinned must return Busy");
            Assert.Null(roMap, "Rejected TryMapCpuReadOnly must output null map");
        }
        finally
        {
            surf.UnpinNativePointer();
        }

        // Part 2: Establish a read-only CPU map first, then acquire an in-flight pin.
        // Unmapping while pinned must fail closed with Busy; after unpinning it must succeed cleanly.
        SurfaceCpuMap map = surf.MapCpuReadOnly();
        try
        {
            Assert.True(surf.IsMapped, "Surface must be mapped after MapCpuReadOnly");
            Assert.True(surf.TryPinNativePointer(out nint pinnedPtr2), "surf.TryPinNativePointer while mapped must succeed");
            Assert.True(pinnedPtr2 != 0, "Second pinned surface pointer must be non-zero");

            try
            {
                OsResult unmapBusy = map.TryDispose();
                Assert.Equal(OsStatusCode.Busy, unmapBusy.Code, "map.TryDispose while pinned must return Busy");
                Assert.False(map.IsDisposed, "Fail-Closed: map must remain active after Busy");
                Assert.True(surf.IsMapped, "Fail-Closed: surface must remain mapped after Busy");
            }
            finally
            {
                surf.UnpinNativePointer();
            }

            OsResult unmapOk = map.TryDispose();
            Assert.Equal(OsStatusCode.Ok, unmapOk.Code, "map.TryDispose after UnpinNativePointer must return Ok");
            Assert.True(map.IsDisposed, "map must be disposed after Ok TryDispose");
            Assert.False(surf.IsMapped, "Surface must be unmapped after Ok TryDispose");
        }
        finally
        {
            map.Dispose();
        }
    }

    private static void TestSurfaceAndCpuMapDisposeDrainsInFlightPin()
    {
        TestHostInterop.ResetFixture();

        using Gfx2dDevice gfx = Gfx2dDevice.OpenAlias("gfx0");
        OsSurface surf = gfx.AllocateSurface(new OsSurfaceSpec(16, 16, PixelFormat.Argb8888), MemoryAllocPolicy.Fast);

        // Part 1: SurfaceCpuMap.Dispose() must wait for an in-flight pin to drain and deterministically unmap
        // (never silently abandoning MAP_STATE_RO).
        SurfaceCpuMap map = surf.MapCpuReadOnly();
        Assert.True(surf.IsMapped, "Surface must be mapped after MapCpuReadOnly");
        Assert.True(surf.TryPinNativePointer(out nint pin1) && pin1 != 0, "First TryPinNativePointer must succeed");

        int unpinned1 = 0;
        Task unpinTask1 = Task.Run(() =>
        {
            Thread.Sleep(20);
            Volatile.Write(ref unpinned1, 1);
            surf.UnpinNativePointer();
        });

        map.Dispose();
        Assert.True(unpinTask1.Wait(TimeSpan.FromSeconds(5)), "Background unpin task 1 timed out");
        Assert.Equal(1, Volatile.Read(ref unpinned1), "map.Dispose() must wait until in-flight pin drains");
        Assert.True(map.IsDisposed, "map.IsDisposed must be true after Dispose()");
        Assert.False(surf.IsMapped, "Surface must be unmapped after map.Dispose() drains pin");

        // Part 2: OsSurface.Dispose() must wait for an in-flight pin to drain and complete native release.
        Assert.True(surf.TryPinNativePointer(out nint pin2) && pin2 != 0, "Second TryPinNativePointer must succeed");

        int unpinned2 = 0;
        Task unpinTask2 = Task.Run(() =>
        {
            Thread.Sleep(20);
            Volatile.Write(ref unpinned2, 1);
            surf.UnpinNativePointer();
        });

        surf.Dispose();
        Assert.True(unpinTask2.Wait(TimeSpan.FromSeconds(5)), "Background unpin task 2 timed out");
        Assert.Equal(1, Volatile.Read(ref unpinned2), "surf.Dispose() must wait until in-flight pin drains");
        Assert.True(surf.IsDisposed, "surf.IsDisposed must be true after Dispose() drains pin");
    }
}
