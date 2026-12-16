using System.Text;

namespace NuttX.Typed.Tests;

internal static unsafe class WaitsetTests
{
    public static void RunAll(TestRunner runner)
    {
        runner.Run("Waitset", "SignalAndWakeAndState", TestSignalAndWakeAndState);
        runner.Run("Waitset", "OneShotAndRearm", TestOneShotAndRearm);
        runner.Run("Waitset", "PeripheralBindingsUartAndGpio", TestPeripheralBindingsUartAndGpio);
        runner.Run("Waitset", "CancellationTokenCancelAndSyncDrain", TestCancellationTokenCancelAndSyncDrain);
        runner.Run("Waitset", "CancellationTokenPreservesRealEvent", TestCancellationTokenPreservesRealEvent);
        runner.Run("Waitset", "FourStepFailClosedShutdownUnblocksWaiter", TestFourStepFailClosedShutdownUnblocksWaiter);
        runner.Run("Waitset", "ConcurrentTryDisposeSerializedWithoutUaf", TestConcurrentTryDispose);
        runner.Run("Waitset", "SingleDisposeAbortsAndDrainsInfiniteWaiter", TestSingleDisposeDrainsInfiniteWaiter);
        runner.Run("Waitset", "MultiWaiterCancelDoesNotLeakOrHang", TestMultiWaiterCancelDoesNotLeakOrHang);
        runner.Run("Waitset", "ConcurrentResetAbortAndDisposeNoDeadlock", TestConcurrentResetAbortAndDisposeNoDeadlock);
        runner.Run("Waitset", "WatchAliasAndOverloadParity", TestWatchAliasAndOverloadParity);
        runner.Run("Waitset", "SingleSlotImmediatePollDoesNotFalseTimeoutOnCancel", TestSingleSlotImmediatePollDoesNotFalseTimeoutOnCancel);
        runner.Run("Waitset", "DisposedTryBindUniformlyReturnsCancelled", TestDisposedTryBindUniformlyReturnsCancelled);
    }

    private static void TestSignalAndWakeAndState()
    {
        TestHostInterop.ResetFixture();

        using var ws = new OsWaitset();
        using WaitsetSignalBinding sig = ws.AttachSignal(userKey: 0xCAFE_0001UL);

        WaitsetState st = ws.GetState();
        Assert.Equal(1u, st.BoundCount, "BoundCount after AttachSignal");
        Assert.False(st.Aborted, "Not aborted initially");

        sig.Signal(0x05u);
        Span<WaitsetEvent> events = stackalloc WaitsetEvent[4];
        int n = ws.Wait(events, OsDeadline.AfterMilliseconds(500));
        Assert.Equal(1, n, "Harvested 1 signal event");
        Assert.True(events[0].IsSignal, "Event IsSignal");
        Assert.Equal(0xCAFE_0001UL, events[0].UserKey, "Signal UserKey");
        Assert.Equal(0x05u, events[0].Events, "Signal event mask");

        ws.Wake();
        int wn = ws.Wait(events, OsDeadline.AfterMilliseconds(500));
        Assert.Equal(1, wn, "Harvested 1 wake event");
        Assert.True(events[0].IsWake, "Event IsWake");
    }

    private static void TestOneShotAndRearm()
    {
        TestHostInterop.ResetFixture();

        using var ws = new OsWaitset();
        using WaitsetSignalBinding sig = ws.AttachSignal(userKey: 42UL, WaitsetFlags.OneShot);

        sig.Signal(0x1u);
        Span<WaitsetEvent> events = stackalloc WaitsetEvent[2];
        int n1 = ws.Wait(events, OsDeadline.AfterMilliseconds(200));
        Assert.Equal(1, n1, "First oneshot delivery");
        Assert.Equal(42UL, events[0].UserKey, "Oneshot UserKey");

        // Signal while disarmed must coalesce without firing until Rearm() is called.
        sig.Signal(0x2u);
        OsResult resDisarmed = ws.TryWait(events, OsDeadline.Immediate, out int n2);
        Assert.Equal(OsStatusCode.Timeout, resDisarmed.Code, "Disarmed oneshot must not fire before Rearm");
        Assert.Equal(0, n2, "No event while disarmed");

        // Rearm() releases the coalesced pending bit (0x2) and ORs new bits (0x4 -> 0x6).
        sig.Rearm();
        sig.Signal(0x4u);
        int n3 = ws.Wait(events, OsDeadline.AfterMilliseconds(200));
        Assert.Equal(1, n3, "Delivery after Rearm");
        Assert.Equal(0x6u, events[0].Events, "Coalesced rearmed event bits (0x2 | 0x4)");
    }

    private static void TestPeripheralBindingsUartAndGpio()
    {
        TestHostInterop.ResetFixture();

        using var ws = new OsWaitset();
        using UartDevice uart = UartDevice.OpenAlias("console");
        using GpioDevice btn = GpioDevice.OpenAlias("btn0");

        using WaitsetBinding uartBinding = ws.Bind(uart, UartEventMask.RxReady, userKey: 100UL);
        using WaitsetBinding btnBinding = ws.Bind(btn, GpioEventMask.Activate, userKey: 200UL);

        byte[] rxPayload = Encoding.ASCII.GetBytes("PING");
        fixed (byte* p = rxPayload)
        {
            TestHostInterop.UartInjectRx(p, (uint)rxPayload.Length);
        }

        TestHostInterop.GpioBtnEdge(rising: 1u);

        Span<WaitsetEvent> events = stackalloc WaitsetEvent[8];
        int total = 0;
        bool sawUart = false;
        bool sawGpio = false;
        for (int attempt = 0; attempt < 4 && (!sawUart || !sawGpio); attempt++)
        {
            OsResult r = ws.TryWait(events, OsDeadline.AfterMilliseconds(200), out int cnt);
            if (r.IsFailed) break;
            total += cnt;
            for (int i = 0; i < cnt; i++)
            {
                if (events[i].UserKey == 100UL && events[i].Family == OsFamilyKind.Uart)
                {
                    Assert.True((events[i].Events & (uint)UartEventMask.RxReady) != 0u, "UART RxReady bit");
                    sawUart = true;
                }
                else if (events[i].UserKey == 200UL && events[i].Family == OsFamilyKind.Gpio)
                {
                    Assert.True((events[i].Events & (uint)GpioEventMask.Activate) != 0u, "GPIO Activate bit");
                    sawGpio = true;
                }
            }
        }

        Assert.True(sawUart, $"Expected UART waitset event (total={total})");
        Assert.True(sawGpio, $"Expected GPIO waitset event (total={total})");

        Span<byte> readBuf = stackalloc byte[16];
        UartRxInfo rxInfo = uart.Read(readBuf, OsDeadline.Immediate);
        Assert.Equal(4u, rxInfo.BytesRead, "UART bytes read");
        Assert.Equal("PING", Encoding.ASCII.GetString(readBuf[..4]), "UART payload");
    }

    private static void TestCancellationTokenCancelAndSyncDrain()
    {
        TestHostInterop.ResetFixture();

        using var ws = new OsWaitset();
        using var cts = new CancellationTokenSource();

        // Trigger cancellation asynchronously while Wait is blocked.
        Task cancelTask = Task.Run(() =>
        {
            Thread.Sleep(30);
            cts.Cancel();
        });

        Assert.Throws<OperationCanceledException>(() =>
        {
            Span<WaitsetEvent> events = stackalloc WaitsetEvent[4];
            ws.Wait(events, OsDeadline.AfterMilliseconds(2000), cts.Token);
        }, "Wait(CancellationToken) must throw OperationCanceledException");

        cancelTask.Wait(TimeSpan.FromSeconds(2));

        // After synchronous drain, waitset must remain clean with 0 bound entries.
        WaitsetState st = ws.GetState();
        Assert.Equal(0u, st.BoundCount, "Cancel helper entry must be detached and freed");
    }

    private static void TestCancellationTokenPreservesRealEvent()
    {
        TestHostInterop.ResetFixture();

        using var ws = new OsWaitset();
        using WaitsetSignalBinding sig = ws.AttachSignal(userKey: 0xBEEFUL);
        using var cts = new CancellationTokenSource();

        // Pre-signal a real event BEFORE entering Wait with a live (not-yet-cancelled) token,
        // and race cancellation concurrently: Wait must deliver the real event, never drop it.
        sig.Signal(0x88u);

        Span<WaitsetEvent> events = stackalloc WaitsetEvent[4];
        int count = ws.Wait(events, OsDeadline.AfterMilliseconds(500), cts.Token);
        Assert.Equal(1, count, "Real event delivered with cancellable token");
        Assert.Equal(0xBEEFUL, events[0].UserKey, "Real event UserKey preserved");
        Assert.Equal(0x88u, events[0].Events, "Real event bits preserved");
    }

    private static void TestFourStepFailClosedShutdownUnblocksWaiter()
    {
        TestHostInterop.ResetFixture();

        var ws = new OsWaitset();
        using var sig = ws.AttachSignal(userKey: 777UL);
        using var entered = new ManualResetEventSlim(false);
        OsResult waiterResult = OsResult.Ok;

        Task waiter = Task.Run(() =>
        {
            var buf = new WaitsetEvent[4];
            entered.Set();
            waiterResult = ws.TryWait(buf, OsDeadline.AfterMilliseconds(3000), out _);
        });

        Assert.True(entered.Wait(TimeSpan.FromSeconds(2)), "Waiter started");
        Thread.Sleep(30); // Let waiter enter native os_waitset_wait

        // Step 1..4 Fail-Closed teardown: Dispose may return Busy once while waiter is unwinding,
        // so retry until waiter exits and TryDispose returns Ok.
        OsResult disposeRes = ws.TryDispose();
        Assert.True(waiter.Wait(TimeSpan.FromSeconds(2)), "Waiter unblocked by Abort");
        Assert.Equal(OsStatusCode.Cancelled, waiterResult.Code, "Blocked waiter receives Cancelled");

        if (disposeRes.Code == OsStatusCode.Busy)
        {
            disposeRes = ws.TryDispose();
        }

        Assert.Equal(OsStatusCode.Ok, disposeRes.Code, "Fail-Closed TryDispose succeeds once waiter drains");
        Assert.True(ws.IsDisposed, "Waitset is disposed");
        Assert.True(sig.IsDisposed, "Tracked binding disposed during teardown");
        Assert.Throws<ObjectDisposedException>(() => ws.GetState(), "Post-dispose call throws ObjectDisposedException");
    }

    private static void TestConcurrentTryDispose()
    {
        TestHostInterop.ResetFixture();

        const int Rounds = 16;
        const int ThreadCount = 8;

        for (int round = 0; round < Rounds; round++)
        {
            var ws = new OsWaitset();
            using WaitsetSignalBinding sig = ws.AttachSignal(userKey: (ulong)(1000 + round));
            sig.Signal(0x1u);

            var results = new OsResult[ThreadCount];
            Exception?[] errors = new Exception?[ThreadCount];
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
                        results[idx] = ws.TryDispose();
                    }
                    catch (Exception ex)
                    {
                        errors[idx] = ex;
                    }
                });
            }

            Assert.True(Task.WaitAll(tasks, TimeSpan.FromSeconds(10)), $"Round {round}: concurrent TryDispose threads timed out");

            int okCount = 0;
            for (int t = 0; t < ThreadCount; t++)
            {
                Assert.Null(errors[t], $"Round {round} thread {t} unexpected exception: {errors[t]}");
                OsStatusCode code = results[t].Code;
                Assert.True(
                    code == OsStatusCode.Ok || code == OsStatusCode.Busy,
                    $"Round {round} thread {t} returned unexpected code {code}");
                if (code == OsStatusCode.Ok)
                {
                    okCount++;
                }
            }

            Assert.True(okCount >= 1, $"Round {round}: at least one TryDispose must succeed");
            Assert.True(ws.IsDisposed, $"Round {round}: waitset must be disposed after concurrent TryDispose");
            Assert.True(sig.IsDisposed, $"Round {round}: tracked binding must be disposed");
            Assert.Equal(OsStatusCode.Ok, ws.TryDispose().Code, $"Round {round}: post-dispose TryDispose is idempotent Ok");
        }
    }

    private static void TestSingleDisposeDrainsInfiniteWaiter()
    {
        TestHostInterop.ResetFixture();

        var ws = new OsWaitset();
        using WaitsetSignalBinding sig = ws.AttachSignal(userKey: 0xDEAD_BEEFUL);
        using var entered = new ManualResetEventSlim(false);
        OsException? waiterException = null;
        Exception? unexpectedException = null;

        Task waiter = Task.Run(() =>
        {
            var buf = new WaitsetEvent[4];
            entered.Set();
            try
            {
                _ = ws.Wait(buf, OsDeadline.Infinite);
            }
            catch (OsException ex)
            {
                waiterException = ex;
            }
            catch (Exception ex)
            {
                unexpectedException = ex;
            }
        });

        Assert.True(entered.Wait(TimeSpan.FromSeconds(2)), "Infinite waiter thread started");
        Thread.Sleep(40); // Ensure waiter is blocked inside native os_waitset_wait

        // Single ws.Dispose() must automatically Abort, wait for blocked waiter to unwind,
        // and complete os_waitset_destroy with no manual retry loop.
        ws.Dispose();

        Assert.True(ws.IsDisposed, "Waitset must already be fully disposed upon single Dispose() return");
        Assert.True(sig.IsDisposed, "Tracked binding must be disposed");
        Assert.True(waiter.Wait(TimeSpan.FromSeconds(2)), "Blocked waiter task must exit promptly");
        Assert.Null(unexpectedException, $"Waiter threw unexpected exception: {unexpectedException}");
        Assert.NotNull(waiterException, "Blocked Wait(Infinite) must unwind with OsException(Cancelled)");
        Assert.Equal(OsStatusCode.Cancelled, waiterException!.Result.Code, "Waiter OsException code must be Cancelled");
        Assert.Throws<ObjectDisposedException>(() => ws.GetState(), "Post-dispose GetState throws ObjectDisposedException");
    }

    private static void TestMultiWaiterCancelDoesNotLeakOrHang()
    {
        // Scenario 1: Thread A waits via TryWait (no CancellationToken), Thread B waits with ctB.
        RunMultiWaiterCancelScenario(waiterAUsesToken: false);

        // Scenario 2: Thread A waits via Wait(ctA) (un-cancelled token), Thread B waits with ctB.
        RunMultiWaiterCancelScenario(waiterAUsesToken: true);
    }

    private static void RunMultiWaiterCancelScenario(bool waiterAUsesToken)
    {
        TestHostInterop.ResetFixture();

        using var ws = new OsWaitset();
        using WaitsetSignalBinding sig = ws.AttachSignal(userKey: 0xAA55_0001UL);
        using var ctsA = new CancellationTokenSource();
        using var ctsB = new CancellationTokenSource();
        using var enteredA = new ManualResetEventSlim(false);
        using var enteredB = new ManualResetEventSlim(false);

        var bufA = new WaitsetEvent[4];
        int countA = 0;
        OsResult resA = OsResult.Ok;
        Exception? errA = null;

        Task waiterA = Task.Run(() =>
        {
            try
            {
                enteredA.Set();
                if (waiterAUsesToken)
                {
                    countA = ws.Wait(bufA, OsDeadline.Infinite, ctsA.Token);
                }
                else
                {
                    resA = ws.TryWait(bufA, OsDeadline.Infinite, out countA);
                }
            }
            catch (Exception ex)
            {
                errA = ex;
            }
        });

        Assert.True(enteredA.Wait(TimeSpan.FromSeconds(2)), "Waiter A started");
        Thread.Sleep(30); // Let waiter A enter native os_waitset_wait first.

        OperationCanceledException? cancelExB = null;
        Exception? unexpectedErrB = null;

        Task waiterB = Task.Run(() =>
        {
            var bufB = new WaitsetEvent[4];
            try
            {
                enteredB.Set();
                _ = ws.Wait(bufB, OsDeadline.Infinite, ctsB.Token);
            }
            catch (OperationCanceledException ex)
            {
                cancelExB = ex;
            }
            catch (Exception ex)
            {
                unexpectedErrB = ex;
            }
        });

        Assert.True(enteredB.Wait(TimeSpan.FromSeconds(2)), "Waiter B started");
        Thread.Sleep(30); // Let waiter B enter native os_waitset_wait second.

        // Even while the internal cancel entry is attached, BoundCount must reflect only real user bindings.
        Assert.Equal(1u, ws.GetState().BoundCount, "BoundCount while internal cancel entry active");

        // Cancelling B must wake B deterministically without hanging and without delivering any spurious event to A.
        ctsB.Cancel();

        Assert.True(waiterB.Wait(TimeSpan.FromSeconds(2)), "Waiter B must exit promptly on ctsB.Cancel()");
        Assert.Null(unexpectedErrB, $"Waiter B threw unexpected exception: {unexpectedErrB}");
        Assert.NotNull(cancelExB, "Waiter B must throw OperationCanceledException");

        // Waiter A must remain blocked (no spurious cancellation event leaked to A).
        Thread.Sleep(40);
        Assert.False(waiterA.IsCompleted, "Waiter A must stay blocked after Waiter B cancellation");

        // Now deliver a real user signal 0x55 and verify Waiter A receives it cleanly.
        sig.Signal(0x55u);
        Assert.True(waiterA.Wait(TimeSpan.FromSeconds(2)), "Waiter A must wake on real signal 0x55");
        Assert.Null(errA, $"Waiter A threw unexpected exception: {errA}");
        Assert.Equal(OsStatusCode.Ok, resA.Code, "Waiter A TryWait status");
        Assert.Equal(1, countA, "Waiter A harvested 1 real event");
        Assert.True(bufA[0].IsSignal, "Waiter A event IsSignal");
        Assert.Equal(0xAA55_0001UL, bufA[0].UserKey, "Waiter A event UserKey");
        Assert.Equal(0x55u, bufA[0].Events, "Waiter A event mask 0x55");

        // After all waiters exit, BoundCount must strictly match the 1 user binding.
        Assert.Equal(1u, ws.GetState().BoundCount, "BoundCount after multi-waiter cancel and real wakeup");
    }

    private static void TestConcurrentResetAbortAndDisposeNoDeadlock()
    {
        TestHostInterop.ResetFixture();

        const int Rounds = 16;

        for (int round = 0; round < Rounds; round++)
        {
            var ws = new OsWaitset();
            using WaitsetSignalBinding sig = ws.AttachSignal(userKey: (ulong)(0x7000 + round));
            using var waiterEntered = new ManualResetEventSlim(false);
            using var resetterReady = new ManualResetEventSlim(false);

            bool stopResetter = false;
            OsResult waiterRes = OsResult.Ok;
            Exception? waiterErr = null;
            Exception? resetterErr = null;
            Exception? disposerErr = null;

            Task waiterTask = Task.Run(() =>
            {
                var buf = new WaitsetEvent[4];
                try
                {
                    waiterEntered.Set();
                    waiterRes = ws.TryWait(buf, OsDeadline.Infinite, out _);
                }
                catch (Exception ex)
                {
                    waiterErr = ex;
                }
            });

            Assert.True(waiterEntered.Wait(TimeSpan.FromSeconds(2)), $"Round {round}: waiter started");
            if ((round & 1) == 0)
            {
                Thread.Sleep(10); // Ensure waiter is blocked inside native os_waitset_wait on even rounds.
            }

            Task resetterTask = Task.Run(() =>
            {
                try
                {
                    resetterReady.Set();
                    while (!Volatile.Read(ref stopResetter))
                    {
                        OsResult r = ws.TryResetAbort();
                        if (r.Code == OsStatusCode.Cancelled)
                        {
                            break;
                        }

                        if (r.Code != OsStatusCode.Ok)
                        {
                            throw new AssertionFailedException($"Round {round}: unexpected TryResetAbort code {r.Code}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    resetterErr = ex;
                }
            });

            Assert.True(resetterReady.Wait(TimeSpan.FromSeconds(2)), $"Round {round}: resetter started");

            Task disposerTask = Task.Run(() =>
            {
                try
                {
                    ws.Dispose();
                }
                catch (Exception ex)
                {
                    disposerErr = ex;
                }
                finally
                {
                    Volatile.Write(ref stopResetter, true);
                }
            });

            bool allExited = Task.WaitAll([waiterTask, resetterTask, disposerTask], TimeSpan.FromSeconds(2));
            Volatile.Write(ref stopResetter, true);

            Assert.True(allExited, $"Round {round}: Concurrent TryWait + TryResetAbort + Dispose deadlocked (>2s)");
            Assert.Null(waiterErr, $"Round {round}: waiter unexpected exception: {waiterErr}");
            Assert.Null(resetterErr, $"Round {round}: resetter unexpected exception: {resetterErr}");
            Assert.Null(disposerErr, $"Round {round}: disposer unexpected exception: {disposerErr}");
            Assert.Equal(OsStatusCode.Cancelled, waiterRes.Code, $"Round {round}: waiter must unwind with Cancelled");
            Assert.True(ws.IsDisposed, $"Round {round}: waitset must be disposed");
            Assert.True(sig.IsDisposed, $"Round {round}: binding must be disposed");
        }
    }

    private static void TestWatchAliasAndOverloadParity()
    {
        TestHostInterop.ResetFixture();

        using var ws = new OsWaitset();
        DeviceDescriptor uartDesc = DeviceTree.ResolveAlias("console", OsFamilyKind.Uart);
        Assert.True(uartDesc.IsValid, "Resolved UART descriptor for wrong-family checks");

        // 1. TryBindUsbDeviceWatch(path, ..., out binding) and overload with out initialState
        OsResult r1 = ws.TryBindUsbDeviceWatch("", UsbDeviceEventMask.All, 1UL, out WaitsetBinding? b1);
        Assert.Equal(OsStatusCode.InvalidArgument, r1.Code, "TryBindUsbDeviceWatch(empty path) -> InvalidArgument");
        Assert.Null(b1, "Failed bind outputs null binding");

        OsResult r2 = ws.TryBindUsbDeviceWatch("/usb\0bad", UsbDeviceEventMask.All, 2UL, out WaitsetBinding? b2, out _);
        Assert.Equal(OsStatusCode.InvalidArgument, r2.Code, "TryBindUsbDeviceWatch(NUL path) -> InvalidArgument");
        Assert.Null(b2, "Failed NUL path outputs null binding");

        OsResult r3 = ws.TryBindUsbDeviceWatch("/dev/typed/usb_no_such_dev", UsbDeviceEventMask.All, 3UL, out WaitsetBinding? b3);
        Assert.Equal(OsStatusCode.NotFound, r3.Code, "TryBindUsbDeviceWatch(missing path, no state) -> NotFound");
        Assert.Null(b3, "Missing USB path outputs null binding");

        OsResult r4 = ws.TryBindUsbDeviceWatch("usb_no_such_dev", UsbDeviceEventMask.All, 4UL, out WaitsetBinding? b4, out _);
        Assert.Equal(OsStatusCode.NotFound, r4.Code, "TryBindUsbDeviceWatch(short missing path, with state) -> NotFound");
        Assert.Null(b4, "Missing USB path (with state) outputs null binding");

        OsResult r4Bad = ws.TryBindUsbDeviceWatch("/usb/bad_prefix", UsbDeviceEventMask.All, 40UL, out WaitsetBinding? b4Bad);
        Assert.Equal(OsStatusCode.InvalidArgument, r4Bad.Code, "TryBindUsbDeviceWatch(non-/dev/typed/ path) -> InvalidArgument");
        Assert.Null(b4Bad, "Malformed USB path outputs null binding");

        // 2. TryBindUsbDeviceWatch(descriptor, ..., out binding) and overload with out initialState
        OsResult r5 = ws.TryBindUsbDeviceWatch(default(DeviceDescriptor), UsbDeviceEventMask.All, 5UL, out WaitsetBinding? b5);
        Assert.Equal(OsStatusCode.InvalidArgument, r5.Code, "TryBindUsbDeviceWatch(default descriptor, no state) -> InvalidArgument");
        Assert.Null(b5, "Default descriptor outputs null binding");

        OsResult r6 = ws.TryBindUsbDeviceWatch(uartDesc, UsbDeviceEventMask.All, 6UL, out WaitsetBinding? b6);
        Assert.Equal(OsStatusCode.TypeMismatch, r6.Code, "TryBindUsbDeviceWatch(UART descriptor, no state) -> TypeMismatch");
        Assert.Null(b6, "Wrong-family descriptor outputs null binding");

        OsResult r7 = ws.TryBindUsbDeviceWatch(uartDesc, UsbDeviceEventMask.All, 7UL, out WaitsetBinding? b7, out _);
        Assert.Equal(OsStatusCode.TypeMismatch, r7.Code, "TryBindUsbDeviceWatch(UART descriptor, with state) -> TypeMismatch");
        Assert.Null(b7, "Wrong-family descriptor (with state) outputs null binding");

        // 3. TryBindUsbDeviceWatchAlias (with and without out initialState, optional true/false)
        OsResult r8 = ws.TryBindUsbDeviceWatchAlias("", UsbDeviceEventMask.All, 8UL, out WaitsetBinding? b8);
        Assert.Equal(OsStatusCode.InvalidArgument, r8.Code, "TryBindUsbDeviceWatchAlias(empty) -> InvalidArgument");
        Assert.Null(b8, "Empty USB alias outputs null binding");

        OsResult r9 = ws.TryBindUsbDeviceWatchAlias("usb_missing", UsbDeviceEventMask.All, 9UL, out WaitsetBinding? b9);
        Assert.Equal(OsStatusCode.InvalidArgument, r9.Code, "TryBindUsbDeviceWatchAlias(missing, optional:false) -> InvalidArgument");
        Assert.Null(b9, "Missing required USB alias outputs null binding");

        OsResult r10 = ws.TryBindUsbDeviceWatchAlias("usb_missing", UsbDeviceEventMask.All, 10UL, out WaitsetBinding? b10, out _, optional: true);
        Assert.Equal(OsStatusCode.NotFound, r10.Code, "TryBindUsbDeviceWatchAlias(missing, optional:true) -> NotFound");
        Assert.Null(b10, "Missing optional USB alias outputs null binding");

        OsResult r11 = ws.TryBindUsbDeviceWatchAlias("console", UsbDeviceEventMask.All, 11UL, out WaitsetBinding? b11);
        Assert.Equal(OsStatusCode.TypeMismatch, r11.Code, "TryBindUsbDeviceWatchAlias(UART alias) -> TypeMismatch");
        Assert.Null(b11, "Wrong-family USB alias outputs null binding");

        // 4. TryBindBlockWatchAlias & TryBindBlockWatch (path + descriptor, with and without initialState)
        OsResult r12 = ws.TryBindBlockWatchAlias("", BlockEventMask.All, 12UL, out WaitsetBinding? b12);
        Assert.Equal(OsStatusCode.InvalidArgument, r12.Code, "TryBindBlockWatchAlias(empty) -> InvalidArgument");
        Assert.Null(b12, "Empty Block alias outputs null binding");

        OsResult r13 = ws.TryBindBlockWatchAlias("blk_missing", BlockEventMask.All, 13UL, out WaitsetBinding? b13);
        Assert.Equal(OsStatusCode.InvalidArgument, r13.Code, "TryBindBlockWatchAlias(missing, optional:false) -> InvalidArgument");
        Assert.Null(b13, "Missing required Block alias outputs null binding");

        OsResult r14 = ws.TryBindBlockWatchAlias("blk_missing", BlockEventMask.All, 14UL, out WaitsetBinding? b14, out _, optional: true);
        Assert.Equal(OsStatusCode.NotFound, r14.Code, "TryBindBlockWatchAlias(missing, optional:true) -> NotFound");
        Assert.Null(b14, "Missing optional Block alias outputs null binding");

        OsResult r15 = ws.TryBindBlockWatchAlias("console", BlockEventMask.All, 15UL, out WaitsetBinding? b15);
        Assert.Equal(OsStatusCode.TypeMismatch, r15.Code, "TryBindBlockWatchAlias(UART alias) -> TypeMismatch");
        Assert.Null(b15, "Wrong-family Block alias outputs null binding");

        OsResult r16 = ws.TryBindBlockWatch("/dev/typed/blk_no_such_dev", BlockEventMask.All, 16UL, out WaitsetBinding? b16);
        Assert.Equal(OsStatusCode.NotFound, r16.Code, "TryBindBlockWatch(missing path, no state) -> NotFound");
        Assert.Null(b16, "Missing Block path outputs null binding");

        OsResult r17 = ws.TryBindBlockWatch(uartDesc, BlockEventMask.All, 17UL, out WaitsetBinding? b17);
        Assert.Equal(OsStatusCode.TypeMismatch, r17.Code, "TryBindBlockWatch(UART descriptor, no state) -> TypeMismatch");
        Assert.Null(b17, "Wrong-family Block descriptor outputs null binding");

        // 4b. Pre-resolution flags & eventMask validation symmetry across Path & Alias tracks
        const WaitsetFlags badFlags = (WaitsetFlags)0x80u;
        OsResult r18a = ws.TryBindUsbDeviceWatch("/dev/typed/usb_no_such_dev", UsbDeviceEventMask.All, 180UL, out WaitsetBinding? b18a, badFlags);
        Assert.Equal(OsStatusCode.InvalidArgument, r18a.Code, "TryBindUsbDeviceWatch(bad flags, missing path) -> InvalidArgument before NotFound");
        Assert.Equal(OsErrorDomain.Core, r18a.Domain, "TryBindUsbDeviceWatch(bad flags) -> Core domain");
        Assert.Null(b18a, "Bad flags USB path outputs null binding");

        OsResult r18b = ws.TryBindBlockWatch("/dev/typed/blk_no_such_dev", BlockEventMask.All, 181UL, out WaitsetBinding? b18b, badFlags);
        Assert.Equal(OsStatusCode.InvalidArgument, r18b.Code, "TryBindBlockWatch(bad flags, missing path) -> InvalidArgument before NotFound");
        Assert.Equal(OsErrorDomain.Core, r18b.Domain, "TryBindBlockWatch(bad flags) -> Core domain");
        Assert.Null(b18b, "Bad flags Block path outputs null binding");

        OsResult r18c = ws.TryBindUsbDeviceWatchAlias("console", UsbDeviceEventMask.None, 182UL, out WaitsetBinding? b18c);
        Assert.Equal(OsStatusCode.InvalidArgument, r18c.Code, "TryBindUsbDeviceWatchAlias(zero mask, wrong-family alias) -> InvalidArgument before TypeMismatch");
        Assert.Equal(OsErrorDomain.Core, r18c.Domain, "TryBindUsbDeviceWatchAlias(zero mask) -> Core domain");
        Assert.Null(b18c, "Zero mask USB alias outputs null binding");

        OsResult r18d = ws.TryBindUsbDeviceWatchAlias("usb_missing", (UsbDeviceEventMask)0x8000u, 183UL, out WaitsetBinding? b18d, optional: true);
        Assert.Equal(OsStatusCode.InvalidArgument, r18d.Code, "TryBindUsbDeviceWatchAlias(unknown mask bit, missing alias) -> InvalidArgument before NotFound");
        Assert.Equal(OsErrorDomain.Core, r18d.Domain, "TryBindUsbDeviceWatchAlias(unknown mask bit) -> Core domain");
        Assert.Null(b18d, "Unknown mask USB alias outputs null binding");

        OsResult r18e = ws.TryBindBlockWatchAlias("console", BlockEventMask.All, 184UL, out WaitsetBinding? b18e, badFlags);
        Assert.Equal(OsStatusCode.InvalidArgument, r18e.Code, "TryBindBlockWatchAlias(bad flags, wrong-family alias) -> InvalidArgument before TypeMismatch");
        Assert.Equal(OsErrorDomain.Core, r18e.Domain, "TryBindBlockWatchAlias(bad flags) -> Core domain");
        Assert.Null(b18e, "Bad flags Block alias outputs null binding");

        OsResult r18f = ws.TryBindBlockWatchAlias("blk_missing", (BlockEventMask)0x8000u, 185UL, out WaitsetBinding? b18f, optional: true);
        Assert.Equal(OsStatusCode.InvalidArgument, r18f.Code, "TryBindBlockWatchAlias(unknown mask bit, missing alias) -> InvalidArgument before NotFound");
        Assert.Equal(OsErrorDomain.Core, r18f.Domain, "TryBindBlockWatchAlias(unknown mask bit) -> Core domain");
        Assert.Null(b18f, "Unknown mask Block alias outputs null binding");

        // 5. Throwing overloads parity (ArgumentNullException & OsException)
        Assert.Throws<ArgumentNullException>(() => ws.BindUsbDeviceWatch((string)null!, UsbDeviceEventMask.All, 18UL), "BindUsbDeviceWatch(null path)");
        Assert.Throws<ArgumentNullException>(() => ws.BindUsbDeviceWatchAlias(null!, UsbDeviceEventMask.All, 19UL), "BindUsbDeviceWatchAlias(null alias)");
        Assert.Throws<ArgumentNullException>(() => ws.BindBlockWatch((string)null!, BlockEventMask.All, 20UL), "BindBlockWatch(null path)");
        Assert.Throws<ArgumentNullException>(() => ws.BindBlockWatchAlias(null!, BlockEventMask.All, 21UL), "BindBlockWatchAlias(null alias)");

        Assert.Throws<OsException>(() => ws.BindUsbDeviceWatch("/dev/typed/usb_no_such_dev", UsbDeviceEventMask.All, 22UL), "BindUsbDeviceWatch missing path throws OsException");
        Assert.Throws<OsException>(() => ws.BindUsbDeviceWatchAlias("usb_missing", UsbDeviceEventMask.All, 23UL), "BindUsbDeviceWatchAlias missing alias throws OsException");
        Assert.Throws<OsException>(() => ws.BindBlockWatchAlias("blk_missing", BlockEventMask.All, 24UL), "BindBlockWatchAlias missing alias throws OsException");

        // Waitset remains completely clean with 0 leaked bindings.
        Assert.Equal(0u, ws.GetState().BoundCount, "BoundCount remains 0 after rejected watch binds");
    }

    private static void TestSingleSlotImmediatePollDoesNotFalseTimeoutOnCancel()
    {
        TestHostInterop.ResetFixture();

        var ws = new OsWaitset();
        using WaitsetSignalBinding sig = ws.AttachSignal(userKey: 0x7700UL);

        int pollHits = 0;
        Span<WaitsetEvent> one = stackalloc WaitsetEvent[1];
        for (int round = 0; round < 16; round++)
        {
            using var cts = new CancellationTokenSource();
            using var entered = new ManualResetEventSlim(false);
            var waiterBuf = new WaitsetEvent[1];
            int waiterCount = 0;
            bool waiterCanceled = false;
            Exception? waiterErr = null;

            Task waiter = Task.Run(() =>
            {
                try
                {
                    entered.Set();
                    waiterCount = ws.Wait(waiterBuf, OsDeadline.Infinite, cts.Token);
                }
                catch (OperationCanceledException)
                {
                    waiterCanceled = true;
                }
                catch (Exception ex)
                {
                    waiterErr = ex;
                }
            });

            Assert.True(entered.Wait(TimeSpan.FromSeconds(2)), $"Round {round}: cancellable waiter started");
            Thread.Sleep(5); // Let waiter enter native os_waitset_wait with _cancelEntry attached.

            // Trigger cancellation (enqueues _cancelEntry) and enqueue real signal 0x77 concurrently.
            cts.Cancel();
            sig.Signal(0x77u);

            one.Clear();
            OsResult pollRes = ws.TryWait(one, OsDeadline.Immediate, out int count);

            Assert.True(waiter.Wait(TimeSpan.FromSeconds(2)), $"Round {round}: cancellable waiter exited");
            Assert.Null(waiterErr, $"Round {round}: waiter unexpected exception: {waiterErr}");

            if (waiterCanceled)
            {
                Assert.Equal(OsStatusCode.Ok, pollRes.Code, $"Round {round}: single-slot immediate poll must not false-timeout on cancel");
                Assert.Equal(1, count, $"Round {round}: single-slot immediate poll count");
                Assert.Equal(0x7700UL, one[0].UserKey, $"Round {round}: single-slot immediate poll UserKey");
                Assert.Equal(0x77u, one[0].Events, $"Round {round}: single-slot immediate poll Events");
                pollHits++;
            }
            else
            {
                Assert.Equal(1, waiterCount, $"Round {round}: waiter harvested real event");
                Assert.Equal(0x77u, waiterBuf[0].Events, $"Round {round}: waiter event mask 0x77");
            }
        }

        Assert.True(pollHits > 0, "Expected single-slot immediate poll to harvest 0x77 while cancel entry was active");

        // Verify disposed OsWaitset watch-alias calls consistently return Cancelled (never NotFound).
        ws.Dispose();
        Assert.True(ws.IsDisposed, "Waitset must be disposed");

        OsResult blkRes = ws.TryBindBlockWatchAlias("blk_missing", BlockEventMask.All, 1UL, out WaitsetBinding? blkBinding);
        Assert.Equal(OsStatusCode.Cancelled, blkRes.Code, "Disposed TryBindBlockWatchAlias must return Cancelled");
        Assert.Null(blkBinding, "Disposed TryBindBlockWatchAlias outputs null binding");

        OsResult blkOptRes = ws.TryBindBlockWatchAlias("blk_missing", BlockEventMask.All, 2UL, out WaitsetBinding? blkOptBinding, out _, optional: true);
        Assert.Equal(OsStatusCode.Cancelled, blkOptRes.Code, "Disposed TryBindBlockWatchAlias(optional) must return Cancelled");
        Assert.Null(blkOptBinding, "Disposed TryBindBlockWatchAlias(optional) outputs null binding");

        OsResult usbRes = ws.TryBindUsbDeviceWatchAlias("usb_missing", UsbDeviceEventMask.All, 3UL, out WaitsetBinding? usbBinding);
        Assert.Equal(OsStatusCode.Cancelled, usbRes.Code, "Disposed TryBindUsbDeviceWatchAlias must return Cancelled");
        Assert.Null(usbBinding, "Disposed TryBindUsbDeviceWatchAlias outputs null binding");

        OsResult usbOptRes = ws.TryBindUsbDeviceWatchAlias("usb_missing", UsbDeviceEventMask.All, 4UL, out WaitsetBinding? usbOptBinding, out _, optional: true);
        Assert.Equal(OsStatusCode.Cancelled, usbOptRes.Code, "Disposed TryBindUsbDeviceWatchAlias(optional) must return Cancelled");
        Assert.Null(usbOptBinding, "Disposed TryBindUsbDeviceWatchAlias(optional) outputs null binding");
    }

    private static void TestDisposedTryBindUniformlyReturnsCancelled()
    {
        TestHostInterop.ResetFixture();

        var ws = new OsWaitset();
        ws.Dispose();
        Assert.True(ws.IsDisposed, "Waitset must be disposed");

        // All 5 TryBind entry rails (Device, DeviceNoMask, WatchPath, WatchAlias, WatchDescriptor)
        // must uniformly return Cancelled on a disposed waitset even when invalid arguments are passed.
        OsResult devRes = ws.TryBind((UartDevice)null!, UartEventMask.All, 1UL, out WaitsetBinding? devBinding);
        Assert.Equal(OsStatusCode.Cancelled, devRes.Code, "Disposed TryBindDevice(null) must return Cancelled");
        Assert.Null(devBinding, "Disposed TryBindDevice outputs null binding");

        OsResult noMaskRes = ws.TryBind((WdtDevice)null!, 2UL, out WaitsetBinding? noMaskBinding);
        Assert.Equal(OsStatusCode.Cancelled, noMaskRes.Code, "Disposed TryBindDeviceNoMask(null) must return Cancelled");
        Assert.Null(noMaskBinding, "Disposed TryBindDeviceNoMask outputs null binding");

        OsResult watchPathUsbRes = ws.TryBindUsbDeviceWatch("", UsbDeviceEventMask.All, 3UL, out WaitsetBinding? watchPathUsbBinding);
        Assert.Equal(OsStatusCode.Cancelled, watchPathUsbRes.Code, "Disposed TryBindWatchPath(empty USB path) must return Cancelled");
        Assert.Null(watchPathUsbBinding, "Disposed TryBindWatchPath(USB) outputs null binding");

        OsResult watchPathBlkRes = ws.TryBindBlockWatch("/bad\0path", BlockEventMask.All, 4UL, out WaitsetBinding? watchPathBlkBinding, out _);
        Assert.Equal(OsStatusCode.Cancelled, watchPathBlkRes.Code, "Disposed TryBindWatchPath(NUL Block path) must return Cancelled");
        Assert.Null(watchPathBlkBinding, "Disposed TryBindWatchPath(Block) outputs null binding");

        OsResult watchAliasRes = ws.TryBindUsbDeviceWatchAlias("", UsbDeviceEventMask.All, 5UL, out WaitsetBinding? watchAliasBinding);
        Assert.Equal(OsStatusCode.Cancelled, watchAliasRes.Code, "Disposed TryBindWatchAlias(empty) must return Cancelled");
        Assert.Null(watchAliasBinding, "Disposed TryBindWatchAlias outputs null binding");

        OsResult watchDescUsbRes = ws.TryBindUsbDeviceWatch(default(DeviceDescriptor), UsbDeviceEventMask.All, 6UL, out WaitsetBinding? watchDescUsbBinding);
        Assert.Equal(OsStatusCode.Cancelled, watchDescUsbRes.Code, "Disposed TryBindWatchDescriptor(default USB) must return Cancelled");
        Assert.Null(watchDescUsbBinding, "Disposed TryBindWatchDescriptor(USB) outputs null binding");

        OsResult watchDescBlkRes = ws.TryBindBlockWatch(default(DeviceDescriptor), BlockEventMask.All, 7UL, out WaitsetBinding? watchDescBlkBinding, out _);
        Assert.Equal(OsStatusCode.Cancelled, watchDescBlkRes.Code, "Disposed TryBindWatchDescriptor(default Block) must return Cancelled");
        Assert.Null(watchDescBlkBinding, "Disposed TryBindWatchDescriptor(Block) outputs null binding");
    }
}
