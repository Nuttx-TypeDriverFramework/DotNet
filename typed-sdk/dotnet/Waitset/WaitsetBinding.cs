using NuttX.Typed.Interop;

namespace NuttX.Typed;

/// <summary>
/// Active binding owned by an <see cref="OsWaitset"/>.
/// Enforces Fail-Closed teardown: unmanaged entry/adapter memory is freed and removed from
/// the owning waitset ONLY when C unbind/detach proves zero in-flight ISR producers.
/// Lock order is strictly monotone: <c>_gate -&gt; _owner._lock</c>.
/// </summary>
public unsafe class WaitsetBinding : IDisposable
{
    private const int StateBound = 0;
    private const int StateUnbound = 1;

    private readonly object _gate = new();
    private readonly OsWaitset _owner;
    private readonly delegate*<nint, OsResult> _unbindFn;
    private readonly bool _allowNotFound;
    private nint _nativePtr;
    private int _state;

    internal WaitsetBinding(
        OsWaitset owner,
        nint nativePtr,
        ulong userKey,
        WaitsetFlags flags,
        delegate*<nint, OsResult> unbindFn,
        bool allowNotFound)
    {
        _owner = owner;
        _nativePtr = nativePtr;
        UserKey = userKey;
        Flags = flags;
        _unbindFn = unbindFn;
        _allowNotFound = allowNotFound;
        _state = StateBound;
    }

    public ulong UserKey { get; }

    public WaitsetFlags Flags { get; }

    public bool IsDisposed => Volatile.Read(ref _state) == StateUnbound;

    public OsResult TryRearm()
        => TryRearmCore(out _);

    public void Rearm()
    {
        OsResult res = TryRearmCore(out bool disposed);
        if (disposed)
        {
            throw new ObjectDisposedException(GetType().Name);
        }

        res.ThrowIfFailed($"{GetType().Name}.Rearm");
    }

    private OsResult TryRearmCore(out bool disposed)
    {
        lock (_gate)
        {
            if (_state != StateBound || _nativePtr == 0)
            {
                disposed = true;
                return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Core);
            }

            disposed = false;
            return NativeWaitset.Rearm(_nativePtr);
        }
    }

    public OsResult TryDispose()
    {
        lock (_gate)
        {
            if (_state == StateUnbound)
            {
                return OsResult.Ok;
            }

            nint ptr = _nativePtr;
            if (ptr == 0)
            {
                Volatile.Write(ref _state, StateUnbound);
                _owner.UnregisterBinding(this);
                return OsResult.Ok;
            }

            OsResult res = _unbindFn(ptr);
            bool safeToFree = res.IsOk || (_allowNotFound && res.Code == OsStatusCode.NotFound);
            if (!safeToFree)
            {
                // Fail-Closed: keep unmanaged memory alive and keep binding tracked in parent
                // so in-flight ISRs never UAF and callers can retry later.
                return res;
            }

            _nativePtr = 0;
            Volatile.Write(ref _state, StateUnbound);
            OsWaitset.FreeAligned8(ptr);
            _owner.UnregisterBinding(this);
            return OsResult.Ok;
        }
    }

    public void Dispose()
    {
        _ = TryDispose();
    }

    internal OsResult TrySignalNative(uint events, out bool disposed)
    {
        lock (_gate)
        {
            if (_state != StateBound || _nativePtr == 0)
            {
                disposed = true;
                return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Core);
            }

            disposed = false;
            return NativeWaitset.Signal(_nativePtr, events);
        }
    }
}

/// <summary>
/// Software signal entry attached to an <see cref="OsWaitset"/> via <see cref="OsWaitset.AttachSignal"/>.
/// </summary>
public sealed unsafe class WaitsetSignalBinding : WaitsetBinding
{
    internal WaitsetSignalBinding(
        OsWaitset owner,
        nint entryPtr,
        ulong userKey,
        WaitsetFlags flags)
        : base(owner, entryPtr, userKey, flags, &NativeWaitset.Detach, allowNotFound: true)
    {
    }

    public OsResult TrySignal(uint events) => TrySignalNative(events, out _);

    public void Signal(uint events)
    {
        OsResult res = TrySignalNative(events, out bool disposed);
        if (disposed)
        {
            throw new ObjectDisposedException(nameof(WaitsetSignalBinding));
        }

        res.ThrowIfFailed("WaitsetSignalBinding.Signal");
    }
}
