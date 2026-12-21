using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

/// <summary>
/// POSIX thread scheduling policies supported by NuttX (<c>sched.h</c>).
/// </summary>
public enum OsThreadSchedPolicy
{
    Fifo = 1,
    RoundRobin = 2,
    Sporadic = 3,
}

/// <summary>
/// Pure POSIX scheduling helper for querying and updating the current thread's
/// priority and scheduling policy via <c>pthread_getschedparam</c> / <c>pthread_setschedparam</c>.
/// </summary>
public static partial class OsThreadScheduler
{
    [LibraryImport(NativeLib.Name, EntryPoint = "GetCurrentThreadPriority")]
    private static partial int NativeGetCurrentThreadPriority();

    [LibraryImport(NativeLib.Name, EntryPoint = "GetCurrentThreadPolicy")]
    private static partial int NativeGetCurrentThreadPolicy();

    [LibraryImport(NativeLib.Name, EntryPoint = "SetCurrentThreadPriority")]
    private static partial int NativeSetCurrentThreadPriority(int priority);

    [LibraryImport(NativeLib.Name, EntryPoint = "SetCurrentThreadPolicy")]
    private static partial int NativeSetCurrentThreadPolicy(int policy);

    /// <summary>
    /// Returns the current thread's scheduling priority, or a negative errno on failure.
    /// </summary>
    public static int GetCurrentPriority() => NativeGetCurrentThreadPriority();

    /// <summary>
    /// Returns the current thread's raw POSIX scheduling policy, or a negative errno on failure.
    /// </summary>
    public static int GetCurrentPolicyRaw() => NativeGetCurrentThreadPolicy();

    /// <summary>
    /// Queries the current thread's scheduling policy.
    /// </summary>
    public static bool TryGetCurrentPolicy(out OsThreadSchedPolicy policy)
    {
        int raw = NativeGetCurrentThreadPolicy();
        if (raw < 0)
        {
            policy = default;
            return false;
        }

        policy = (OsThreadSchedPolicy)raw;
        return true;
    }

    /// <summary>
    /// Sets the current thread's scheduling priority. Returns 0 on success or a negative errno on failure.
    /// </summary>
    public static int SetCurrentPriority(int priority) => NativeSetCurrentThreadPriority(priority);

    /// <summary>
    /// Sets the current thread's scheduling policy. Returns 0 on success or a negative errno on failure.
    /// </summary>
    public static int SetCurrentPolicy(OsThreadSchedPolicy policy) => NativeSetCurrentThreadPolicy((int)policy);

    /// <summary>
    /// Sets the current thread's raw POSIX scheduling policy. Returns 0 on success or a negative errno on failure.
    /// </summary>
    public static int SetCurrentPolicyRaw(int policy) => NativeSetCurrentThreadPolicy(policy);
}
