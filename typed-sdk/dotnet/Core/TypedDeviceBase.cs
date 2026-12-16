namespace NuttX.Typed;

/// <summary>
/// Base class for all typed peripheral wrappers backed by a 32-bit generational handle.
/// Enforces a 3-state close machine (<c>0 = Open</c>, <c>1 = Closing</c>, <c>2 = Closed</c>)
/// serialized on <c>_closeGate</c> with rollback on non-OK close so callers can abort active I/O and retry.
/// </summary>
public abstract class TypedDeviceBase : IDisposable
{
    private const int StateOpen = 0;
    private const int StateClosing = 1;
    private const int StateClosed = 2;

    private readonly object _closeGate = new();
    private readonly uint _handle;
    private int _state;
    private int _closingThreadId;

    protected TypedDeviceBase(uint handle)
    {
        if (handle == 0u)
        {
            throw new ArgumentException("Device handle must be non-zero.", nameof(handle));
        }

        _handle = handle;
        _state = StateOpen;
    }

    protected uint NativeHandle => _handle;

    internal uint RawHandle => Volatile.Read(ref _state) == StateOpen ? _handle : 0u;

    public bool IsDisposed => Volatile.Read(ref _state) == StateClosed;

    protected bool IsClosing => Volatile.Read(ref _state) == StateClosing;

    protected uint GetHandleOrThrow()
    {
        if (Volatile.Read(ref _state) != StateOpen)
        {
            throw new ObjectDisposedException(GetType().Name);
        }

        return _handle;
    }

    protected bool TryGetHandle(out uint handle)
    {
        if (Volatile.Read(ref _state) == StateOpen)
        {
            handle = _handle;
            return true;
        }

        handle = 0u;
        return false;
    }

    protected unsafe OsResult TryAbortNative(OsErrorDomain domain, delegate*<uint, OsResult> nativeAbort)
    {
        if (Volatile.Read(ref _state) == StateClosed)
        {
            return DeviceOpenHelper.DisposedResult(domain);
        }

        return nativeAbort(_handle);
    }

    protected unsafe void AbortNative(delegate*<uint, OsResult> nativeAbort, string operation)
    {
        if (Volatile.Read(ref _state) == StateClosed)
        {
            throw new ObjectDisposedException(GetType().Name);
        }

        nativeAbort(_handle).ThrowIfFailed(operation);
    }

    protected unsafe OsResult TryInvokeNative(OsErrorDomain domain, delegate*<uint, OsResult> nativeFn)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(domain);
        }

        return nativeFn(handle);
    }

    protected unsafe void InvokeNative(delegate*<uint, OsResult> nativeFn, string operation)
    {
        uint handle = GetHandleOrThrow();
        nativeFn(handle).ThrowIfFailed(operation);
    }

    protected unsafe OsResult TryQueryNative<T>(OsErrorDomain domain, delegate*<uint, T*, OsResult> nativeFn, out T result)
        where T : unmanaged
    {
        result = default;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(domain);
        }

        T raw = default;
        OsResult res = nativeFn(handle, &raw);
        if (res.IsOk)
        {
            result = raw;
        }

        return res;
    }

    protected unsafe T QueryNative<T>(delegate*<uint, T*, OsResult> nativeFn, string operation)
        where T : unmanaged
    {
        uint handle = GetHandleOrThrow();
        T raw = default;
        nativeFn(handle, &raw).ThrowIfFailed(operation);
        return raw;
    }

    protected unsafe OsResult TryInvokeWithDeadline(
        OsErrorDomain domain,
        delegate*<uint, OsDeadline, OsResult> nativeFn,
        OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(domain);
        }

        return nativeFn(handle, deadline);
    }

    protected unsafe void InvokeWithDeadline(
        delegate*<uint, OsDeadline, OsResult> nativeFn,
        OsDeadline deadline,
        string operation)
    {
        uint handle = GetHandleOrThrow();
        nativeFn(handle, deadline).ThrowIfFailed(operation);
    }

    protected unsafe OsResult TryQueryWithDeadline<T>(
        OsErrorDomain domain,
        delegate*<uint, T*, OsDeadline, OsResult> nativeFn,
        OsDeadline deadline,
        out T result)
        where T : unmanaged
    {
        result = default;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(domain);
        }

        T raw = default;
        OsResult res = nativeFn(handle, &raw, deadline);
        if (res.IsOk)
        {
            result = raw;
        }

        return res;
    }

    protected unsafe T QueryWithDeadline<T>(
        delegate*<uint, T*, OsDeadline, OsResult> nativeFn,
        OsDeadline deadline,
        string operation)
        where T : unmanaged
    {
        uint handle = GetHandleOrThrow();
        T raw = default;
        nativeFn(handle, &raw, deadline).ThrowIfFailed(operation);
        return raw;
    }

    protected virtual OsResult OnBeforeClose(OsDeadline deadline) => OsResult.Ok;

    protected abstract OsResult CloseNative(uint handle, OsDeadline deadline);

    public OsResult TryClose(OsDeadline deadline)
        => TryCloseCore(deadline, waitIfClosing: false);

    public void Close(OsDeadline deadline)
    {
        TryClose(deadline).ThrowIfFailed($"{GetType().Name}.Close");
    }

    public void Dispose()
    {
        _ = TryCloseCore(OsDeadline.Infinite, waitIfClosing: true);
    }

    private OsResult TryCloseCore(OsDeadline deadline, bool waitIfClosing)
    {
        lock (_closeGate)
        {
            while (true)
            {
                if (_state == StateClosed)
                {
                    return OsResult.Ok;
                }

                if (_state == StateClosing)
                {
                    if (!waitIfClosing || _closingThreadId == Environment.CurrentManagedThreadId)
                    {
                        return OsResult.FromError(OsStatusCode.Busy, OsErrorDomain.Core);
                    }

                    Monitor.Wait(_closeGate);
                    continue;
                }

                Volatile.Write(ref _state, StateClosing);
                _closingThreadId = Environment.CurrentManagedThreadId;
                break;
            }
        }

        bool closed = false;
        try
        {
            OsResult pre = OnBeforeClose(deadline);
            if (pre.IsFailed)
            {
                return pre;
            }

            OsResult res = CloseNative(_handle, deadline);
            if (res.IsOk)
            {
                lock (_closeGate)
                {
                    Volatile.Write(ref _state, StateClosed);
                    _closingThreadId = 0;
                    Monitor.PulseAll(_closeGate);
                }

                closed = true;
            }

            return res;
        }
        finally
        {
            if (!closed)
            {
                lock (_closeGate)
                {
                    Volatile.Write(ref _state, StateOpen);
                    _closingThreadId = 0;
                    Monitor.PulseAll(_closeGate);
                }
            }
        }
    }
}
