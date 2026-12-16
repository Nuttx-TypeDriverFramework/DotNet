using System.Buffers;
using System.Runtime.InteropServices;
using System.Text;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

internal unsafe delegate TResult Utf8SpanFunc<TResult>(byte* utf8NullTerminated);

internal unsafe delegate TResult Utf8SpanFunc<TState, TResult>(byte* utf8NullTerminated, TState state);

internal unsafe delegate TResult Utf8SpanRefFunc<TState, TResult>(byte* utf8NullTerminated, ref TState state);

internal unsafe delegate TResult NativeAliasRefFunc<TState, out TResult>(NativeAlias* alias, ref TState state);

/// <summary>
/// Stack-allocated UTF-8 NUL-terminated path and identifier marshaling helper.
/// Uses exact-sized <c>stackalloc</c> up to 128 bytes and falls back to <see cref="ArrayPool{T}.Shared"/>.
/// Rejects embedded NUL characters to prevent C string truncation attacks.
/// </summary>
internal static unsafe class Utf8PathHelper
{
    private const int StackThreshold = 128;
    private static ReadOnlySpan<byte> DevicePathPrefix => "/dev/typed/"u8;

    internal static bool IsValidNonEmpty(string? text)
        => !string.IsNullOrEmpty(text) && text.IndexOf('\0') < 0;

    internal static TResult WithUtf8NullTerminated<TResult>(string text, Utf8SpanFunc<TResult> callback)
    {
        ArgumentNullException.ThrowIfNull(text);
        return WithEncodedNullTerminated(
            ReadOnlySpan<byte>.Empty,
            text.AsSpan(),
            ref callback,
            static (byte* ptr, ref Utf8SpanFunc<TResult> cb) => cb(ptr));
    }

    internal static TResult WithUtf8NullTerminated<TState, TResult>(
        string text,
        TState state,
        Utf8SpanFunc<TState, TResult> callback)
    {
        ArgumentNullException.ThrowIfNull(text);
        var box = (State: state, Callback: callback);
        return WithEncodedNullTerminated(
            ReadOnlySpan<byte>.Empty,
            text.AsSpan(),
            ref box,
            static (byte* ptr, ref (TState State, Utf8SpanFunc<TState, TResult> Callback) b) => b.Callback(ptr, b.State));
    }

    internal static TResult WithUtf8NullTerminated<TState, TResult>(
        string text,
        ref TState state,
        Utf8SpanRefFunc<TState, TResult> callback)
    {
        ArgumentNullException.ThrowIfNull(text);
        return WithEncodedNullTerminated(ReadOnlySpan<byte>.Empty, text.AsSpan(), ref state, callback);
    }

    internal static OsResult TryWithDevicePath<TState>(
        string path,
        OsErrorDomain domain,
        ref TState state,
        Utf8SpanRefFunc<TState, OsResult> callback)
    {
        if (!IsValidNonEmpty(path))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, domain);
        }

        ReadOnlySpan<char> span = path.AsSpan();
        return WithEncodedNullTerminated(GetDevicePathPrefix(span), span, ref state, callback);
    }

    internal static OsResult TryWithDevicePath(
        string path,
        OsErrorDomain domain,
        delegate*<byte*, OsResult> callback)
    {
        if (callback == null)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, domain);
        }

        var state = new StatelessPathState(callback);
        return TryWithDevicePath(
            path,
            domain,
            ref state,
            static (byte* utf8Path, ref StatelessPathState s) => s.Callback(utf8Path));
    }

    internal static OsResult WithNativeAlias<TState>(
        string alias,
        bool optional,
        OsErrorDomain domain,
        ref TState state,
        NativeAliasRefFunc<TState, OsResult> callback)
    {
        if (!IsValidNonEmpty(alias))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, domain);
        }

        var box = (Optional: optional ? (byte)1 : (byte)0, State: state, Callback: callback);
        try
        {
            return WithEncodedNullTerminated(
                ReadOnlySpan<byte>.Empty,
                alias.AsSpan(),
                ref box,
                static (byte* utf8Alias, ref (byte Optional, TState State, NativeAliasRefFunc<TState, OsResult> Callback) b) =>
                {
                    NativeAlias nativeAlias = new()
                    {
                        Name = utf8Alias,
                        Optional = b.Optional
                    };
                    return b.Callback(&nativeAlias, ref b.State);
                });
        }
        finally
        {
            state = box.State;
        }
    }

    internal static OsResult WithNativeAlias(
        string alias,
        bool optional,
        OsErrorDomain domain,
        delegate*<NativeAlias*, OsResult> callback)
    {
        if (callback == null)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, domain);
        }

        var state = new StatelessAliasState(callback);
        return WithNativeAlias(
            alias,
            optional,
            domain,
            ref state,
            static (NativeAlias* nativeAlias, ref StatelessAliasState s) => s.Callback(nativeAlias));
    }

    internal static string? PtrToStringUtf8(nint ptr)
        => ptr == 0 ? null : Marshal.PtrToStringUTF8(ptr);

    internal static string PtrToStringUtf8OrEmpty(nint ptr)
        => ptr == 0 ? string.Empty : (Marshal.PtrToStringUTF8(ptr) ?? string.Empty);

    private static ReadOnlySpan<byte> GetDevicePathPrefix(ReadOnlySpan<char> aliasOrPath)
        => (aliasOrPath.Length > 0 && aliasOrPath[0] == '/')
            ? ReadOnlySpan<byte>.Empty
            : DevicePathPrefix;

    private static TResult WithEncodedNullTerminated<TState, TResult>(
        ReadOnlySpan<byte> prefix,
        ReadOnlySpan<char> text,
        ref TState state,
        Utf8SpanRefFunc<TState, TResult> callback)
    {
        if (text.IndexOf('\0') >= 0)
        {
            throw new ArgumentException("String cannot contain embedded NUL characters.", nameof(text));
        }

        int maxBytes = checked(prefix.Length + Encoding.UTF8.GetMaxByteCount(text.Length) + 1);
        if (maxBytes <= StackThreshold)
        {
            byte* stackBuf = stackalloc byte[maxBytes];
            Span<byte> dest = new(stackBuf, maxBytes);
            if (!prefix.IsEmpty)
            {
                prefix.CopyTo(dest);
            }

            int written = Encoding.UTF8.GetBytes(text, dest.Slice(prefix.Length, maxBytes - prefix.Length - 1));
            stackBuf[prefix.Length + written] = 0;
            return callback(stackBuf, ref state);
        }

        byte[] rented = ArrayPool<byte>.Shared.Rent(maxBytes);
        try
        {
            Span<byte> dest = rented.AsSpan();
            if (!prefix.IsEmpty)
            {
                prefix.CopyTo(dest);
            }

            int written = Encoding.UTF8.GetBytes(text, dest.Slice(prefix.Length, rented.Length - prefix.Length - 1));
            rented[prefix.Length + written] = 0;
            fixed (byte* ptr = rented)
            {
                return callback(ptr, ref state);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private readonly struct StatelessPathState(delegate*<byte*, OsResult> callback)
    {
        public readonly delegate*<byte*, OsResult> Callback = callback;
    }

    private readonly struct StatelessAliasState(delegate*<NativeAlias*, OsResult> callback)
    {
        public readonly delegate*<NativeAlias*, OsResult> Callback = callback;
    }
}
