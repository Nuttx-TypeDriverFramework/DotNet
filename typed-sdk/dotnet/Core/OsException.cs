namespace NuttX.Typed;

/// <summary>
/// Exception raised when a NuttX Typed Driver Framework operation returns a non-OK <see cref="OsResult"/>.
/// </summary>
public sealed class OsException : Exception
{
    public OsResult Result { get; }

    public OsStatusCode StatusCode => Result.Code;

    public OsErrorDomain Domain => Result.Domain;

    public uint Detail => Result.Detail;

    public OsException(OsResult result, string? operation = null)
        : base(FormatMessage(result, operation, null))
    {
        Result = result;
    }

    public OsException(OsResult result, string? operation, string? extraMessage)
        : base(FormatMessage(result, operation, extraMessage))
    {
        Result = result;
    }

    private static string FormatMessage(OsResult result, string? operation, string? extraMessage)
    {
        string prefix = string.IsNullOrEmpty(operation)
            ? "NuttX typed operation failed"
            : $"{operation} failed";

        string core = $"{prefix}: {result.Code} (domain={result.Domain}, flags=0x{result.Flags:X2}, detail=0x{result.Detail:X8})";
        return string.IsNullOrEmpty(extraMessage) ? core : $"{core} - {extraMessage}";
    }
}
