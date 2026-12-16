using System.Text;

namespace NuttX.Typed;

/// <summary>
/// Fixed-width native C byte buffer UTF-8 decoding helper.
/// </summary>
internal static unsafe class NativeStringHelper
{
    internal static string DecodeFixedUtf8(byte* ptr, int maxBytes)
    {
        if (ptr == null || maxBytes <= 0)
        {
            return string.Empty;
        }

        int len = 0;
        while (len < maxBytes && ptr[len] != 0)
        {
            len++;
        }

        return len == 0
            ? string.Empty
            : Encoding.UTF8.GetString(new ReadOnlySpan<byte>(ptr, len));
    }
}
