using NuttX.Typed.Interop;
using SysNativeMemory = System.Runtime.InteropServices.NativeMemory;

namespace NuttX.Typed;

/// <summary>
/// ISR-safe event multiplexing waitset wrapping C <c>os_waitset</c> in 8-byte-aligned pinned unmanaged storage.
/// Strictly enforces 4-step Fail-Closed teardown and multi-waiter private <see cref="CancellationToken"/> coordination.
/// </summary>
public sealed unsafe partial class OsWaitset : IDisposable
{
    private const int StateOpen = 0;
    private const int StateClosing = 1;
    private const int StateClosed = 2;

    // Reserved custom source kind (>= OS_WAITSET_SOURCE_CUSTOM_MIN == 0x1000) used exclusively
    // by OsWaitset's shared internal CancellationToken coordinator; stripped from all user batches.
    private const uint InternalCancelSourceKind = 0x7FFF_FFFFu;

    private readonly object _lock = new();
    private readonly HashSet<WaitsetBinding> _bindings = new();
    private readonly uint _entryBytes;
    private nint _wsPtr;
    private nint _cancelEntry;
    private bool _cancelEntryAttached;
    private int _cancelWaiters;
    private int _pendingCancelCount;
    private int _state;
    private int _activeOps;
    private bool _disposeInProgress;
    private int _disposeThreadId;

    public OsWaitset()
    {
        uint wsBytes = 0;
        uint entryBytes = 0;
        NativeWaitset.GetSizes(&wsBytes, &entryBytes);
        if (wsBytes == 0 || entryBytes == 0)
        {
            throw new InvalidOperationException("Failed to query native os_waitset storage sizes.");
        }

        nint ptr = AllocZeroedAligned8(wsBytes);
        bool initialized = false;
        try
        {
            OsResult res = NativeWaitset.Init(ptr);
            res.ThrowIfFailed("OsWaitset.Init");
            initialized = true;
        }
        finally
        {
            if (!initialized)
            {
                FreeAligned8(ptr);
            }
        }

        _wsPtr = ptr;
        _entryBytes = entryBytes;
        _state = StateOpen;
    }

    public bool IsDisposed => Volatile.Read(ref _state) == StateClosed;

    internal static nint AllocZeroedAligned8(uint bytes)
    {
        void* ptr = SysNativeMemory.AlignedAlloc(bytes, 8u);
        SysNativeMemory.Clear(ptr, bytes);
        return (nint)ptr;
    }

    internal static void FreeAligned8(nint ptr)
    {
        if (ptr != 0)
        {
            SysNativeMemory.AlignedFree((void*)ptr);
        }
    }

    public OsResult TryAttachSignal(
        ulong userKey,
        out WaitsetSignalBinding? binding,
        WaitsetFlags flags = WaitsetFlags.None)
        => TryAttachSignalCore(userKey, flags, out binding, out _);

    public WaitsetSignalBinding AttachSignal(ulong userKey, WaitsetFlags flags = WaitsetFlags.None)
    {
        OsResult res = TryAttachSignalCore(userKey, flags, out WaitsetSignalBinding? binding, out bool disposed);
        if (disposed)
        {
            throw new ObjectDisposedException(nameof(OsWaitset));
        }

        res.ThrowIfFailed("OsWaitset.AttachSignal");
        return binding!;
    }

    private OsResult TryAttachSignalCore(
        ulong userKey,
        WaitsetFlags flags,
        out WaitsetSignalBinding? binding,
        out bool disposed)
    {
        var state = new SignalBindState(userKey, (uint)flags);
        return TryBindCore(
            _entryBytes,
            userKey,
            flags,
            ref state,
            &BindSignalNative,
            &NativeWaitset.Detach,
            allowNotFoundOnUnbind: true,
            &CreateSignalBinding,
            out binding,
            out disposed);
    }

    internal OsResult TryBindDevice(
        TypedDeviceBase device,
        WaitsetAdapterKind kind,
        uint eventMask,
        ulong userKey,
        WaitsetFlags flags,
        delegate*<nint, nint, uint, uint, ulong, uint, OsResult> nativeBind,
        delegate*<nint, OsResult> nativeUnbind,
        out WaitsetBinding? binding)
    {
        binding = null;
        if (Volatile.Read(ref _state) != StateOpen)
        {
            return OsResult.FromError(OsStatusCode.Cancelled, OsErrorDomain.Core);
        }

        if (device is null)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, DomainFor(kind));
        }

        uint handle = device.RawHandle;
        if (handle == 0u)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, DomainFor(kind));
        }

        return TryBindHandleCore(handle, kind, eventMask, userKey, flags, nativeBind, nativeUnbind, out binding, out _);
    }

    internal WaitsetBinding BindDevice(
        TypedDeviceBase device,
        WaitsetAdapterKind kind,
        uint eventMask,
        ulong userKey,
        WaitsetFlags flags,
        delegate*<nint, nint, uint, uint, ulong, uint, OsResult> nativeBind,
        delegate*<nint, OsResult> nativeUnbind)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (Volatile.Read(ref _state) != StateOpen)
        {
            throw new ObjectDisposedException(nameof(OsWaitset));
        }

        uint handle = device.RawHandle;
        if (handle == 0u)
        {
            throw new ObjectDisposedException(device.GetType().Name);
        }

        OsResult res = TryBindHandleCore(
            handle,
            kind,
            eventMask,
            userKey,
            flags,
            nativeBind,
            nativeUnbind,
            out WaitsetBinding? binding,
            out bool disposed);
        if (disposed)
        {
            throw new ObjectDisposedException(nameof(OsWaitset));
        }

        res.ThrowIfFailed($"OsWaitset.Bind({kind})");
        return binding!;
    }

    internal OsResult TryBindDeviceNoMask(
        TypedDeviceBase device,
        WaitsetAdapterKind kind,
        ulong userKey,
        WaitsetFlags flags,
        delegate*<nint, nint, uint, ulong, uint, OsResult> nativeBind,
        delegate*<nint, OsResult> nativeUnbind,
        out WaitsetBinding? binding)
    {
        binding = null;
        if (Volatile.Read(ref _state) != StateOpen)
        {
            return OsResult.FromError(OsStatusCode.Cancelled, OsErrorDomain.Core);
        }

        if (device is null)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, DomainFor(kind));
        }

        uint handle = device.RawHandle;
        if (handle == 0u)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, DomainFor(kind));
        }

        return TryBindHandleNoMaskCore(handle, kind, userKey, flags, nativeBind, nativeUnbind, out binding, out _);
    }

    internal WaitsetBinding BindDeviceNoMask(
        TypedDeviceBase device,
        WaitsetAdapterKind kind,
        ulong userKey,
        WaitsetFlags flags,
        delegate*<nint, nint, uint, ulong, uint, OsResult> nativeBind,
        delegate*<nint, OsResult> nativeUnbind)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (Volatile.Read(ref _state) != StateOpen)
        {
            throw new ObjectDisposedException(nameof(OsWaitset));
        }

        uint handle = device.RawHandle;
        if (handle == 0u)
        {
            throw new ObjectDisposedException(device.GetType().Name);
        }

        OsResult res = TryBindHandleNoMaskCore(
            handle,
            kind,
            userKey,
            flags,
            nativeBind,
            nativeUnbind,
            out WaitsetBinding? binding,
            out bool disposed);
        if (disposed)
        {
            throw new ObjectDisposedException(nameof(OsWaitset));
        }

        res.ThrowIfFailed($"OsWaitset.Bind({kind})");
        return binding!;
    }

    internal OsResult TryBindWatchPath<TState>(
        string path,
        WaitsetAdapterKind kind,
        uint eventMask,
        ulong userKey,
        WaitsetFlags flags,
        delegate*<nint, nint, byte*, uint, ulong, uint, nint, OsResult> nativeBindPath,
        delegate*<nint, OsResult> nativeUnbind,
        out WaitsetBinding? binding,
        out TState initialState)
        where TState : unmanaged
        => TryBindWatchPathCore(
            path,
            kind,
            eventMask,
            userKey,
            flags,
            nativeBindPath,
            nativeUnbind,
            out binding,
            out initialState,
            out _);

    private OsResult TryBindWatchPathCore<TState>(
        string path,
        WaitsetAdapterKind kind,
        uint eventMask,
        ulong userKey,
        WaitsetFlags flags,
        delegate*<nint, nint, byte*, uint, ulong, uint, nint, OsResult> nativeBindPath,
        delegate*<nint, OsResult> nativeUnbind,
        out WaitsetBinding? binding,
        out TState initialState,
        out bool disposed)
        where TState : unmanaged
    {
        binding = null;
        initialState = default;
        disposed = false;
        if (Volatile.Read(ref _state) != StateOpen)
        {
            disposed = true;
            return OsResult.FromError(OsStatusCode.Cancelled, OsErrorDomain.Core);
        }

        if (!Utf8PathHelper.IsValidNonEmpty(path))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, DomainFor(kind));
        }

        var state = new WatchPathBindState<TState>
        {
            Path = path,
            Domain = DomainFor(kind),
            BindFn = nativeBindPath,
            EventMask = eventMask,
            UserKey = userKey,
            Flags = (uint)flags
        };

        OsResult res = TryBindCore(
            NativeWaitset.GetAdapterSize((uint)kind),
            userKey,
            flags,
            ref state,
            &BindWatchPathNative<TState>,
            nativeUnbind,
            allowNotFoundOnUnbind: false,
            &CreateAdapterBinding,
            out binding,
            out disposed);
        if (res.IsOk)
        {
            initialState = state.InitialState;
        }

        return res;
    }

    internal WaitsetBinding BindWatchPath<TState>(
        string path,
        WaitsetAdapterKind kind,
        uint eventMask,
        ulong userKey,
        WaitsetFlags flags,
        delegate*<nint, nint, byte*, uint, ulong, uint, nint, OsResult> nativeBindPath,
        delegate*<nint, OsResult> nativeUnbind,
        out TState initialState)
        where TState : unmanaged
    {
        ArgumentNullException.ThrowIfNull(path);
        OsResult res = TryBindWatchPathCore(
            path,
            kind,
            eventMask,
            userKey,
            flags,
            nativeBindPath,
            nativeUnbind,
            out WaitsetBinding? binding,
            out initialState,
            out bool disposed);
        if (disposed)
        {
            throw new ObjectDisposedException(nameof(OsWaitset));
        }

        res.ThrowIfFailed($"OsWaitset.Bind({kind}, {path})");
        return binding!;
    }

    internal OsResult TryBindWatchAlias<TState>(
        string alias,
        bool optional,
        WaitsetAdapterKind kind,
        uint eventMask,
        ulong userKey,
        WaitsetFlags flags,
        delegate*<nint, nint, nint, uint, ulong, uint, nint, OsResult> nativeBindDevice,
        delegate*<nint, OsResult> nativeUnbind,
        out WaitsetBinding? binding,
        out TState initialState)
        where TState : unmanaged
        => TryBindWatchAliasCore(
            alias,
            optional,
            kind,
            eventMask,
            userKey,
            flags,
            nativeBindDevice,
            nativeUnbind,
            out binding,
            out initialState,
            out _);

    private OsResult TryBindWatchAliasCore<TState>(
        string alias,
        bool optional,
        WaitsetAdapterKind kind,
        uint eventMask,
        ulong userKey,
        WaitsetFlags flags,
        delegate*<nint, nint, nint, uint, ulong, uint, nint, OsResult> nativeBindDevice,
        delegate*<nint, OsResult> nativeUnbind,
        out WaitsetBinding? binding,
        out TState initialState,
        out bool disposed)
        where TState : unmanaged
    {
        binding = null;
        initialState = default;
        disposed = false;
        if (Volatile.Read(ref _state) != StateOpen)
        {
            disposed = true;
            return OsResult.FromError(OsStatusCode.Cancelled, OsErrorDomain.Core);
        }

        if (!Utf8PathHelper.IsValidNonEmpty(alias))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, DomainFor(kind));
        }

        uint allMask = AllWatchEventMask(kind);
        if (eventMask == 0u ||
            (eventMask & ~allMask) != 0u ||
            ((uint)flags & ~(uint)WaitsetFlags.OneShot) != 0u)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Core);
        }

        OsFamilyKind expectedFamily = ExpectedWatchFamily(kind);
        OsResult resolveRes = DeviceTree.TryResolveAlias(alias, expectedFamily, out DeviceDescriptor desc, optional);
        if (resolveRes.IsFailed)
        {
            return resolveRes;
        }

        if (!desc.IsValid)
        {
            return OsResult.FromError(OsStatusCode.NotFound, DomainFor(kind));
        }

        return TryBindWatchDescriptorCore(
            desc,
            kind,
            eventMask,
            userKey,
            flags,
            nativeBindDevice,
            nativeUnbind,
            out binding,
            out initialState,
            out disposed);
    }

    internal WaitsetBinding BindWatchAlias<TState>(
        string alias,
        WaitsetAdapterKind kind,
        uint eventMask,
        ulong userKey,
        WaitsetFlags flags,
        delegate*<nint, nint, nint, uint, ulong, uint, nint, OsResult> nativeBindDevice,
        delegate*<nint, OsResult> nativeUnbind,
        out TState initialState)
        where TState : unmanaged
    {
        ArgumentNullException.ThrowIfNull(alias);
        OsResult res = TryBindWatchAliasCore(
            alias,
            optional: false,
            kind,
            eventMask,
            userKey,
            flags,
            nativeBindDevice,
            nativeUnbind,
            out WaitsetBinding? binding,
            out initialState,
            out bool disposed);
        if (disposed)
        {
            throw new ObjectDisposedException(nameof(OsWaitset));
        }

        res.ThrowIfFailed($"OsWaitset.Bind({kind}, alias:{alias})");
        return binding!;
    }

    internal OsResult TryBindWatchDescriptor<TState>(
        DeviceDescriptor descriptor,
        WaitsetAdapterKind kind,
        uint eventMask,
        ulong userKey,
        WaitsetFlags flags,
        delegate*<nint, nint, nint, uint, ulong, uint, nint, OsResult> nativeBindDevice,
        delegate*<nint, OsResult> nativeUnbind,
        out WaitsetBinding? binding,
        out TState initialState)
        where TState : unmanaged
        => TryBindWatchDescriptorCore(
            descriptor,
            kind,
            eventMask,
            userKey,
            flags,
            nativeBindDevice,
            nativeUnbind,
            out binding,
            out initialState,
            out _);

    private OsResult TryBindWatchDescriptorCore<TState>(
        DeviceDescriptor descriptor,
        WaitsetAdapterKind kind,
        uint eventMask,
        ulong userKey,
        WaitsetFlags flags,
        delegate*<nint, nint, nint, uint, ulong, uint, nint, OsResult> nativeBindDevice,
        delegate*<nint, OsResult> nativeUnbind,
        out WaitsetBinding? binding,
        out TState initialState,
        out bool disposed)
        where TState : unmanaged
    {
        binding = null;
        initialState = default;
        disposed = false;
        if (Volatile.Read(ref _state) != StateOpen)
        {
            disposed = true;
            return OsResult.FromError(OsStatusCode.Cancelled, OsErrorDomain.Core);
        }

        if (!descriptor.IsValid)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, DomainFor(kind));
        }

        OsFamilyKind expectedFamily = ExpectedWatchFamily(kind);
        if (expectedFamily != OsFamilyKind.None && descriptor.Family != expectedFamily)
        {
            return OsResult.FromError(OsStatusCode.TypeMismatch, DomainFor(kind));
        }

        var state = new WatchDescriptorBindState<TState>
        {
            BindFn = nativeBindDevice,
            DeviceHandle = descriptor.NativeHandle,
            EventMask = eventMask,
            UserKey = userKey,
            Flags = (uint)flags
        };

        OsResult res = TryBindCore(
            NativeWaitset.GetAdapterSize((uint)kind),
            userKey,
            flags,
            ref state,
            &BindWatchDescriptorNative<TState>,
            nativeUnbind,
            allowNotFoundOnUnbind: false,
            &CreateAdapterBinding,
            out binding,
            out disposed);
        if (res.IsOk)
        {
            initialState = state.InitialState;
        }

        return res;
    }

    internal WaitsetBinding BindWatchDescriptor<TState>(
        DeviceDescriptor descriptor,
        WaitsetAdapterKind kind,
        uint eventMask,
        ulong userKey,
        WaitsetFlags flags,
        delegate*<nint, nint, nint, uint, ulong, uint, nint, OsResult> nativeBindDevice,
        delegate*<nint, OsResult> nativeUnbind,
        out TState initialState)
        where TState : unmanaged
    {
        OsResult res = TryBindWatchDescriptorCore(
            descriptor,
            kind,
            eventMask,
            userKey,
            flags,
            nativeBindDevice,
            nativeUnbind,
            out WaitsetBinding? binding,
            out initialState,
            out bool disposed);
        if (disposed)
        {
            throw new ObjectDisposedException(nameof(OsWaitset));
        }

        res.ThrowIfFailed($"OsWaitset.Bind({kind}, {descriptor.Name})");
        return binding!;
    }

    public OsResult TryWait(Span<WaitsetEvent> destination, OsDeadline deadline, out int count)
        => TryWaitCore(destination, deadline, out count, out _);

    private OsResult TryWaitCore(
        Span<WaitsetEvent> destination,
        OsDeadline deadline,
        out int count,
        out bool disposed)
    {
        count = 0;
        disposed = false;
        if (destination.IsEmpty)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Core);
        }

        if (!TryEnterOp(out nint wsPtr))
        {
            disposed = true;
            return OsResult.FromError(OsStatusCode.Cancelled, OsErrorDomain.Core);
        }

        try
        {
            return WaitAndFilterCore(
                wsPtr,
                destination,
                deadline,
                cancelState: null,
                cancellationToken: default,
                out count);
        }
        finally
        {
            ExitOp();
        }
    }

    public int Wait(Span<WaitsetEvent> destination, OsDeadline deadline)
    {
        if (destination.IsEmpty)
        {
            throw new ArgumentException("Destination buffer must be non-empty.", nameof(destination));
        }

        OsResult res = TryWaitCore(destination, deadline, out int count, out bool disposed);
        if (disposed)
        {
            throw new ObjectDisposedException(nameof(OsWaitset));
        }

        res.ThrowIfFailed("OsWaitset.Wait");
        return count;
    }

    public int Wait(Span<WaitsetEvent> destination, OsDeadline deadline, CancellationToken cancellationToken)
    {
        if (destination.IsEmpty)
        {
            throw new ArgumentException("Destination buffer must be non-empty.", nameof(destination));
        }

        if (!cancellationToken.CanBeCanceled)
        {
            return Wait(destination, deadline);
        }

        if (Volatile.Read(ref _state) != StateOpen)
        {
            throw new ObjectDisposedException(nameof(OsWaitset));
        }

        cancellationToken.ThrowIfCancellationRequested();

        // Pre-allocate shared internal cancel entry outside TryEnterOp so OOM never leaks _activeOps.
        nint preAllocCancelEntry = Volatile.Read(ref _cancelEntry) == 0
            ? AllocZeroedAligned8(_entryBytes)
            : 0;

        if (!TryEnterOp(out nint wsPtr))
        {
            FreeAligned8(preAllocCancelEntry);
            throw new ObjectDisposedException(nameof(OsWaitset));
        }

        bool countedWaiter = false;
        CancelWaitState? cancelState = null;
        CancellationTokenRegistration reg = default;

        try
        {
            lock (_lock)
            {
                if (_cancelEntry == 0)
                {
                    _cancelEntry = preAllocCancelEntry;
                    preAllocCancelEntry = 0;
                }

                if (_cancelWaiters == 0 && !_cancelEntryAttached)
                {
                    OsResult attachRes = NativeWaitset.Attach(
                        wsPtr,
                        _cancelEntry,
                        InternalCancelSourceKind,
                        userKey: 0UL,
                        flags: 0u);
                    if (attachRes.IsFailed)
                    {
                        attachRes.ThrowIfFailed("OsWaitset.Wait(attach cancel entry)");
                    }

                    _cancelEntryAttached = true;
                }

                _cancelWaiters++;
                countedWaiter = true;
            }

            if (preAllocCancelEntry != 0)
            {
                FreeAligned8(preAllocCancelEntry);
                preAllocCancelEntry = 0;
            }

            cancelState = new CancelWaitState(this);
            reg = cancellationToken.Register(
                static state => ((CancelWaitState)state!).OnCanceled(),
                cancelState);

            OsResult waitRes = WaitAndFilterCore(
                wsPtr,
                destination,
                deadline,
                cancelState,
                cancellationToken,
                out int count);

            if (waitRes.IsOk)
            {
                return count;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(cancellationToken);
            }

            waitRes.ThrowIfFailed("OsWaitset.Wait");
            return 0;
        }
        finally
        {
            if (preAllocCancelEntry != 0)
            {
                FreeAligned8(preAllocCancelEntry);
            }

            // Strictly synchronously drain any in-flight cancellation callback BEFORE
            // decrementing _cancelWaiters or detaching _cancelEntry (NEVER use Unregister()).
            reg.Dispose();

            if (countedWaiter)
            {
                lock (_lock)
                {
                    cancelState?.DrainUnconsumedLocked();
                    _cancelWaiters--;
                    if (_cancelWaiters == 0 && _cancelEntryAttached)
                    {
                        OsResult detachRes = NativeWaitset.Detach(_cancelEntry);
                        if (detachRes.IsOk || detachRes.Code == OsStatusCode.NotFound)
                        {
                            _cancelEntryAttached = false;
                        }
                    }
                    else if (_pendingCancelCount > 0 && _cancelEntryAttached)
                    {
                        _ = NativeWaitset.Signal(_cancelEntry, 1u);
                    }
                }
            }

            ExitOp();
        }
    }

    public OsResult TryWake()
        => TryWakeCore(out _);

    private OsResult TryWakeCore(out bool disposed)
    {
        if (!TryEnterOp(out nint wsPtr))
        {
            disposed = true;
            return OsResult.FromError(OsStatusCode.Cancelled, OsErrorDomain.Core);
        }

        disposed = false;
        try
        {
            return NativeWaitset.Wake(wsPtr);
        }
        finally
        {
            ExitOp();
        }
    }

    public void Wake()
    {
        OsResult res = TryWakeCore(out bool disposed);
        if (disposed)
        {
            throw new ObjectDisposedException(nameof(OsWaitset));
        }

        res.ThrowIfFailed("OsWaitset.Wake");
    }

    public OsResult TryAbort()
        => TryAbortCore(out _);

    private OsResult TryAbortCore(out bool disposed)
    {
        lock (_lock)
        {
            if (_state != StateOpen || _wsPtr == 0)
            {
                disposed = true;
                return OsResult.FromError(OsStatusCode.Cancelled, OsErrorDomain.Core);
            }

            disposed = false;
            OsResult res = NativeWaitset.Abort(_wsPtr);
            Monitor.PulseAll(_lock);
            return res;
        }
    }

    public void Abort()
    {
        OsResult res = TryAbortCore(out bool disposed);
        if (disposed)
        {
            throw new ObjectDisposedException(nameof(OsWaitset));
        }

        res.ThrowIfFailed("OsWaitset.Abort");
    }

    public OsResult TryResetAbort()
        => TryResetAbortCore(out _);

    private OsResult TryResetAbortCore(out bool disposed)
    {
        lock (_lock)
        {
            if (_state != StateOpen || _wsPtr == 0)
            {
                disposed = true;
                return OsResult.FromError(OsStatusCode.Cancelled, OsErrorDomain.Core);
            }

            disposed = false;
            return NativeWaitset.ResetAbort(_wsPtr);
        }
    }

    public void ResetAbort()
    {
        OsResult res = TryResetAbortCore(out bool disposed);
        if (disposed)
        {
            throw new ObjectDisposedException(nameof(OsWaitset));
        }

        res.ThrowIfFailed("OsWaitset.ResetAbort");
    }

    public OsResult TryGetState(out WaitsetState state)
        => TryGetStateCore(out state, out _);

    private OsResult TryGetStateCore(out WaitsetState state, out bool disposed)
    {
        state = default;
        lock (_lock)
        {
            if (_state != StateOpen || _wsPtr == 0)
            {
                disposed = true;
                return OsResult.FromError(OsStatusCode.Cancelled, OsErrorDomain.Core);
            }

            disposed = false;
            WaitsetState raw = default;
            OsResult res = NativeWaitset.GetState(_wsPtr, &raw);
            if (res.IsOk)
            {
                state = _cancelEntryAttached && raw.BoundCount > 0u
                    ? raw.WithBoundCount(raw.BoundCount - 1u)
                    : raw;
            }

            return res;
        }
    }

    public WaitsetState GetState()
    {
        OsResult res = TryGetStateCore(out WaitsetState state, out bool disposed);
        if (disposed)
        {
            throw new ObjectDisposedException(nameof(OsWaitset));
        }

        res.ThrowIfFailed("OsWaitset.GetState");
        return state;
    }

    /// <summary>
    /// Strict non-blocking 4-step Fail-Closed teardown:
    /// (1) mark closing to reject new operations and serialize concurrent teardown,
    /// (2) <c>os_waitset_abort</c> linearized under <c>_lock</c> so <see cref="TryResetAbort"/> can never clear it,
    /// (3) Fail-Closed unbind all active bindings and detach any residual internal cancel entry,
    /// (4) <c>os_waitset_destroy</c> and free native memory ONLY when destroy returns <c>OS_OK</c>.
    /// </summary>
    public OsResult TryDispose()
        => TryDisposeCore(waitForActiveOps: false);

    public void Dispose()
    {
        _ = TryDisposeCore(waitForActiveOps: true);
    }

    internal void UnregisterBinding(WaitsetBinding binding)
    {
        lock (_lock)
        {
            _bindings.Remove(binding);
            if (_state == StateClosing)
            {
                Monitor.PulseAll(_lock);
            }
        }
    }

    private OsResult WaitAndFilterCore(
        nint wsPtr,
        Span<WaitsetEvent> destination,
        OsDeadline deadline,
        CancelWaitState? cancelState,
        CancellationToken cancellationToken,
        out int count)
    {
        count = 0;
        bool polledImmediateAfterCancel = false;
        OsDeadline currentDeadline = deadline;

        while (true)
        {
            uint outCount = 0;
            OsResult waitRes;
            fixed (WaitsetEvent* eventsPtr = destination)
            {
                waitRes = NativeWaitset.Wait(wsPtr, eventsPtr, (uint)destination.Length, &outCount, currentDeadline);
            }

            if (waitRes.IsFailed)
            {
                return waitRes;
            }

            int harvested = checked((int)outCount);
            int realCount = 0;
            bool sawCancelEvent = false;

            for (int i = 0; i < harvested; i++)
            {
                if (destination[i].SourceKindRaw == InternalCancelSourceKind)
                {
                    sawCancelEvent = true;
                    continue;
                }

                if (realCount != i)
                {
                    destination[realCount] = destination[i];
                }

                realCount++;
            }

            bool relayYield = false;
            if (sawCancelEvent)
            {
                lock (_lock)
                {
                    if (cancelState is not null && cancellationToken.IsCancellationRequested)
                    {
                        _ = cancelState.TryConsumeLocked();
                    }

                    if (_pendingCancelCount > 0 && _cancelEntryAttached)
                    {
                        _ = NativeWaitset.Signal(_cancelEntry, 1u);
                        relayYield = true;
                    }
                }
            }

            // Never swallow real device/signal events harvested in the same batch as a cancel pulse.
            if (realCount > 0)
            {
                count = realCount;
                return OsResult.Ok;
            }

            if (cancelState is not null && cancellationToken.IsCancellationRequested)
            {
                return OsResult.FromError(OsStatusCode.Cancelled, OsErrorDomain.Core);
            }

            if (deadline == OsDeadline.Immediate || deadline.IsExpired)
            {
                if (sawCancelEvent && !polledImmediateAfterCancel)
                {
                    polledImmediateAfterCancel = true;
                    currentDeadline = OsDeadline.Immediate;
                    continue;
                }

                return OsResult.FromError(OsStatusCode.Timeout, OsErrorDomain.Core);
            }

            if (relayYield)
            {
                lock (_lock)
                {
                    if (_state == StateOpen && _pendingCancelCount > 0)
                    {
                        if (deadline == OsDeadline.Infinite || !deadline.IsExpired)
                        {
                            _ = Monitor.Wait(_lock, 1);
                        }
                    }

                    if (cancelState is not null && cancellationToken.IsCancellationRequested)
                    {
                        _ = cancelState.TryConsumeLocked();
                        return OsResult.FromError(OsStatusCode.Cancelled, OsErrorDomain.Core);
                    }
                }
            }
        }
    }

    private OsResult TryDisposeCore(bool waitForActiveOps)
    {
        nint wsPtr;
        WaitsetBinding[] snapshot;

        lock (_lock)
        {
            while (true)
            {
                if (_state == StateClosed)
                {
                    return OsResult.Ok;
                }

                if (_disposeInProgress)
                {
                    if (!waitForActiveOps || _disposeThreadId == Environment.CurrentManagedThreadId)
                    {
                        return OsResult.FromError(OsStatusCode.Busy, OsErrorDomain.Core);
                    }

                    Monitor.Wait(_lock);
                    continue;
                }

                wsPtr = _wsPtr;
                if (wsPtr == 0)
                {
                    Volatile.Write(ref _state, StateClosed);
                    Monitor.PulseAll(_lock);
                    return OsResult.Ok;
                }

                // Allocate snapshot BEFORE mutating _state or _disposeInProgress so managed OOM
                // leaves the waitset unpolluted and safely retryable, with zero allocations or
                // throwing statements between _disposeInProgress = true and try.
                snapshot = _bindings.Count > 0 ? [.. _bindings] : Array.Empty<WaitsetBinding>();

                // Step 1 & 2 (linearized under _lock with TryAbort/TryResetAbort):
                // Once StateClosing is latched, TryResetAbort() is permanently rejected under _lock,
                // guaranteeing the abort barrier cannot be cleared while teardown awaits active ops.
                Volatile.Write(ref _state, StateClosing);
                _ = NativeWaitset.Abort(wsPtr);
                _disposeInProgress = true;
                _disposeThreadId = Environment.CurrentManagedThreadId;
                Monitor.PulseAll(_lock);
                break;
            }
        }

        try
        {
            // Step 3: Fail-Closed unbind every tracked binding.
            OsResult firstBindingError = DisposeBindingSnapshot(snapshot);
            if (firstBindingError.IsFailed)
            {
                return firstBindingError;
            }

            // Step 4: verify (or wait for) zero active managed operations and zero remaining bindings.
            WaitsetBinding[] lateSnapshot;
            lock (_lock)
            {
                if (waitForActiveOps)
                {
                    while (_activeOps > 0)
                    {
                        Monitor.Wait(_lock);
                    }
                }
                else if (_activeOps > 0 || _bindings.Count > 0)
                {
                    return OsResult.FromError(OsStatusCode.Busy, OsErrorDomain.Core);
                }

                lateSnapshot = _bindings.Count > 0 ? [.. _bindings] : Array.Empty<WaitsetBinding>();
            }

            if (lateSnapshot.Length > 0)
            {
                OsResult lateError = DisposeBindingSnapshot(lateSnapshot);
                if (lateError.IsFailed)
                {
                    return lateError;
                }

                lock (_lock)
                {
                    if (_bindings.Count > 0 || _activeOps > 0)
                    {
                        return OsResult.FromError(OsStatusCode.Busy, OsErrorDomain.Core);
                    }
                }
            }

            // Ensure any residual shared cancel entry is detached once all active ops have quiesced.
            lock (_lock)
            {
                if (_cancelEntryAttached && _cancelEntry != 0)
                {
                    OsResult cancelDetachRes = NativeWaitset.Detach(_cancelEntry);
                    if (cancelDetachRes.IsOk || cancelDetachRes.Code == OsStatusCode.NotFound)
                    {
                        _cancelEntryAttached = false;
                    }
                    else
                    {
                        return cancelDetachRes;
                    }
                }
            }

            OsResult destroyRes = NativeWaitset.Destroy(wsPtr);
            if (destroyRes.IsFailed)
            {
                return destroyRes;
            }

            lock (_lock)
            {
                if (_state != StateClosed && _wsPtr == wsPtr)
                {
                    nint cancelPtr = _cancelEntry;
                    _wsPtr = 0;
                    _cancelEntry = 0;
                    _cancelEntryAttached = false;
                    Volatile.Write(ref _state, StateClosed);
                    FreeAligned8(cancelPtr);
                    FreeAligned8(wsPtr);
                }
            }

            return OsResult.Ok;
        }
        finally
        {
            lock (_lock)
            {
                _disposeInProgress = false;
                _disposeThreadId = 0;
                Monitor.PulseAll(_lock);
            }
        }
    }

    private static OsResult DisposeBindingSnapshot(WaitsetBinding[] snapshot)
    {
        OsResult firstFailure = OsResult.Ok;
        for (int i = 0; i < snapshot.Length; i++)
        {
            OsResult unbindRes = snapshot[i].TryDispose();
            if (unbindRes.IsFailed && firstFailure.IsOk)
            {
                firstFailure = unbindRes;
            }
        }

        return firstFailure;
    }

    private OsResult TryBindHandleCore(
        uint handle,
        WaitsetAdapterKind kind,
        uint eventMask,
        ulong userKey,
        WaitsetFlags flags,
        delegate*<nint, nint, uint, uint, ulong, uint, OsResult> nativeBind,
        delegate*<nint, OsResult> nativeUnbind,
        out WaitsetBinding? binding,
        out bool disposed)
    {
        var state = new HandleBindState(nativeBind, handle, eventMask, userKey, (uint)flags);
        return TryBindCore(
            NativeWaitset.GetAdapterSize((uint)kind),
            userKey,
            flags,
            ref state,
            &BindHandleNative,
            nativeUnbind,
            allowNotFoundOnUnbind: false,
            &CreateAdapterBinding,
            out binding,
            out disposed);
    }

    private OsResult TryBindHandleNoMaskCore(
        uint handle,
        WaitsetAdapterKind kind,
        ulong userKey,
        WaitsetFlags flags,
        delegate*<nint, nint, uint, ulong, uint, OsResult> nativeBind,
        delegate*<nint, OsResult> nativeUnbind,
        out WaitsetBinding? binding,
        out bool disposed)
    {
        var state = new HandleNoMaskBindState(nativeBind, handle, userKey, (uint)flags);
        return TryBindCore(
            NativeWaitset.GetAdapterSize((uint)kind),
            userKey,
            flags,
            ref state,
            &BindHandleNoMaskNative,
            nativeUnbind,
            allowNotFoundOnUnbind: false,
            &CreateAdapterBinding,
            out binding,
            out disposed);
    }

    private OsResult TryBindCore<TState, TBinding>(
        uint allocBytes,
        ulong userKey,
        WaitsetFlags flags,
        ref TState state,
        delegate*<nint, nint, ref TState, OsResult> bindNative,
        delegate*<nint, OsResult> unbindNative,
        bool allowNotFoundOnUnbind,
        delegate*<OsWaitset, nint, ulong, WaitsetFlags, delegate*<nint, OsResult>, bool, TBinding> createBinding,
        out TBinding? binding,
        out bool disposed)
        where TBinding : WaitsetBinding
    {
        binding = null;
        disposed = false;
        if (Volatile.Read(ref _state) != StateOpen)
        {
            disposed = true;
            return OsResult.FromError(OsStatusCode.Cancelled, OsErrorDomain.Core);
        }

        if (allocBytes == 0)
        {
            return OsResult.FromError(OsStatusCode.Unsupported, OsErrorDomain.Core);
        }

        // Allocate BEFORE entering op so OOM never leaks _activeOps.
        nint nativePtr = AllocZeroedAligned8(allocBytes);
        if (!TryEnterOp(out nint wsPtr))
        {
            FreeAligned8(nativePtr);
            disposed = true;
            return OsResult.FromError(OsStatusCode.Cancelled, OsErrorDomain.Core);
        }

        bool opActive = true;
        bool nativeBound = false;
        bool committed = false;

        try
        {
            OsResult bindRes = bindNative(wsPtr, nativePtr, ref state);
            if (bindRes.IsFailed)
            {
                return bindRes;
            }

            nativeBound = true;
            TBinding created = createBinding(this, nativePtr, userKey, flags, unbindNative, allowNotFoundOnUnbind);
            bool open = TryCommitBinding(created);
            opActive = false;
            committed = true;

            if (!open)
            {
                _ = created.TryDispose();
                disposed = true;
                return OsResult.FromError(OsStatusCode.Cancelled, OsErrorDomain.Core);
            }

            binding = created;
            return OsResult.Ok;
        }
        finally
        {
            if (!committed)
            {
                RollbackUncommitted(nativePtr, nativeBound, opActive, unbindNative, allowNotFoundOnUnbind);
            }
        }
    }

    private static WaitsetSignalBinding CreateSignalBinding(
        OsWaitset owner,
        nint nativePtr,
        ulong userKey,
        WaitsetFlags flags,
        delegate*<nint, OsResult> unbindFn,
        bool allowNotFound)
        => new(owner, nativePtr, userKey, flags);

    private static WaitsetBinding CreateAdapterBinding(
        OsWaitset owner,
        nint nativePtr,
        ulong userKey,
        WaitsetFlags flags,
        delegate*<nint, OsResult> unbindFn,
        bool allowNotFound)
        => new(owner, nativePtr, userKey, flags, unbindFn, allowNotFound);

    private static OsResult BindSignalNative(nint wsPtr, nint entryPtr, ref SignalBindState s)
        => NativeWaitset.Attach(wsPtr, entryPtr, (uint)WaitsetSourceKind.Signal, s.UserKey, s.Flags);

    private static OsResult BindHandleNative(nint wsPtr, nint adapterPtr, ref HandleBindState s)
        => s.BindFn(wsPtr, adapterPtr, s.Handle, s.EventMask, s.UserKey, s.Flags);

    private static OsResult BindHandleNoMaskNative(nint wsPtr, nint adapterPtr, ref HandleNoMaskBindState s)
        => s.BindFn(wsPtr, adapterPtr, s.Handle, s.UserKey, s.Flags);

    private static OsResult BindWatchPathNative<TState>(
        nint wsPtr,
        nint adapterPtr,
        ref WatchPathBindState<TState> state)
        where TState : unmanaged
    {
        state.WsPtr = wsPtr;
        state.AdapterPtr = adapterPtr;
        return Utf8PathHelper.TryWithDevicePath(
            state.Path,
            state.Domain,
            ref state,
            static (byte* utf8Path, ref WatchPathBindState<TState> s) =>
            {
                TState localInitial = default;
                OsResult r = s.BindFn(
                    s.WsPtr,
                    s.AdapterPtr,
                    utf8Path,
                    s.EventMask,
                    s.UserKey,
                    s.Flags,
                    (nint)(&localInitial));
                if (r.IsOk)
                {
                    s.InitialState = localInitial;
                }

                return r;
            });
    }

    private static OsResult BindWatchDescriptorNative<TState>(
        nint wsPtr,
        nint adapterPtr,
        ref WatchDescriptorBindState<TState> s)
        where TState : unmanaged
    {
        TState localInitial = default;
        OsResult r = s.BindFn(
            wsPtr,
            adapterPtr,
            s.DeviceHandle,
            s.EventMask,
            s.UserKey,
            s.Flags,
            (nint)(&localInitial));
        if (r.IsOk)
        {
            s.InitialState = localInitial;
        }

        return r;
    }

    private void RollbackUncommitted(
        nint nativePtr,
        bool nativeBound,
        bool opActive,
        delegate*<nint, OsResult> unbindFn,
        bool allowNotFound)
    {
        if (nativePtr != 0)
        {
            if (nativeBound)
            {
                OsResult unbindRes = unbindFn(nativePtr);
                if (unbindRes.IsOk || (allowNotFound && unbindRes.Code == OsStatusCode.NotFound))
                {
                    FreeAligned8(nativePtr);
                }
            }
            else
            {
                FreeAligned8(nativePtr);
            }
        }

        if (opActive)
        {
            ExitOp();
        }
    }

    private bool TryCommitBinding(WaitsetBinding created)
    {
        lock (_lock)
        {
            _bindings.Add(created);
            _activeOps--;
            bool open = _state == StateOpen;
            if (!open && _activeOps == 0)
            {
                Monitor.PulseAll(_lock);
            }

            return open;
        }
    }

    private bool TryEnterOp(out nint wsPtr)
    {
        lock (_lock)
        {
            if (_state != StateOpen || _wsPtr == 0)
            {
                wsPtr = 0;
                return false;
            }

            _activeOps++;
            wsPtr = _wsPtr;
            return true;
        }
    }

    private void ExitOp()
    {
        lock (_lock)
        {
            _activeOps--;
            if (_activeOps == 0 && _state == StateClosing)
            {
                Monitor.PulseAll(_lock);
            }
        }
    }

    private static OsErrorDomain DomainFor(WaitsetAdapterKind kind) => kind switch
    {
        WaitsetAdapterKind.Uart => OsErrorDomain.Uart,
        WaitsetAdapterKind.Can => OsErrorDomain.Can,
        WaitsetAdapterKind.AdcStream => OsErrorDomain.Adc,
        WaitsetAdapterKind.Input => OsErrorDomain.Input,
        WaitsetAdapterKind.UsbSerial
            or WaitsetAdapterKind.UsbBulk
            or WaitsetAdapterKind.UsbNet
            or WaitsetAdapterKind.UsbMsc
            or WaitsetAdapterKind.UsbDevWatch => OsErrorDomain.Usb,
        WaitsetAdapterKind.Rtc => OsErrorDomain.Rtc,
        WaitsetAdapterKind.Gpio => OsErrorDomain.Gpio,
        WaitsetAdapterKind.Timer => OsErrorDomain.Timer,
        WaitsetAdapterKind.Wdt => OsErrorDomain.Wdt,
        WaitsetAdapterKind.Dac => OsErrorDomain.Dac,
        WaitsetAdapterKind.Display => OsErrorDomain.Display,
        WaitsetAdapterKind.Eth => OsErrorDomain.Net,
        WaitsetAdapterKind.Block or WaitsetAdapterKind.BlockWatch => OsErrorDomain.Storage,
        _ => OsErrorDomain.Core
    };

    private static OsFamilyKind ExpectedWatchFamily(WaitsetAdapterKind kind) => kind switch
    {
        WaitsetAdapterKind.UsbDevWatch => OsFamilyKind.UsbDev,
        WaitsetAdapterKind.BlockWatch => OsFamilyKind.Block,
        _ => OsFamilyKind.None
    };

    private static uint AllWatchEventMask(WaitsetAdapterKind kind) => kind switch
    {
        WaitsetAdapterKind.UsbDevWatch => (uint)UsbDeviceEventMask.All,
        WaitsetAdapterKind.BlockWatch => (uint)BlockEventMask.All,
        _ => 0u
    };

    private sealed class CancelWaitState(OsWaitset owner)
    {
        private bool _signaled;
        private bool _consumed;

        public void OnCanceled()
        {
            lock (owner._lock)
            {
                if (_signaled)
                {
                    return;
                }

                _signaled = true;
                owner._pendingCancelCount++;
                if (owner._cancelEntryAttached && owner._cancelEntry != 0)
                {
                    _ = NativeWaitset.Signal(owner._cancelEntry, 1u);
                }
            }
        }

        public bool TryConsumeLocked()
        {
            if (!_signaled || _consumed)
            {
                return false;
            }

            _consumed = true;
            owner._pendingCancelCount--;
            Monitor.PulseAll(owner._lock);
            return true;
        }

        public void DrainUnconsumedLocked()
        {
            _ = TryConsumeLocked();
        }
    }

    private readonly struct SignalBindState(ulong userKey, uint flags)
    {
        public readonly ulong UserKey = userKey;
        public readonly uint Flags = flags;
    }

    private readonly struct HandleBindState(
        delegate*<nint, nint, uint, uint, ulong, uint, OsResult> bindFn,
        uint handle,
        uint eventMask,
        ulong userKey,
        uint flags)
    {
        public readonly delegate*<nint, nint, uint, uint, ulong, uint, OsResult> BindFn = bindFn;
        public readonly uint Handle = handle;
        public readonly uint EventMask = eventMask;
        public readonly ulong UserKey = userKey;
        public readonly uint Flags = flags;
    }

    private readonly struct HandleNoMaskBindState(
        delegate*<nint, nint, uint, ulong, uint, OsResult> bindFn,
        uint handle,
        ulong userKey,
        uint flags)
    {
        public readonly delegate*<nint, nint, uint, ulong, uint, OsResult> BindFn = bindFn;
        public readonly uint Handle = handle;
        public readonly ulong UserKey = userKey;
        public readonly uint Flags = flags;
    }

    private struct WatchPathBindState<TState> where TState : unmanaged
    {
        public string Path;
        public OsErrorDomain Domain;
        public delegate*<nint, nint, byte*, uint, ulong, uint, nint, OsResult> BindFn;
        public nint WsPtr;
        public nint AdapterPtr;
        public uint EventMask;
        public ulong UserKey;
        public uint Flags;
        public TState InitialState;
    }

    private struct WatchDescriptorBindState<TState> where TState : unmanaged
    {
        public delegate*<nint, nint, nint, uint, ulong, uint, nint, OsResult> BindFn;
        public nint DeviceHandle;
        public uint EventMask;
        public ulong UserKey;
        public uint Flags;
        public TState InitialState;
    }
}
