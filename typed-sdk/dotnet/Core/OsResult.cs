using System.Runtime.InteropServices;

namespace NuttX.Typed;

/// <summary>
/// Canonical status codes mirroring C <c>os_status_code</c> in <c>nuttx/typed/types.h</c>.
/// </summary>
public enum OsStatusCode : ushort
{
    Ok = 0,
    Pending = 1,
    Busy = 2,
    NoMemory = 3,
    InvalidArgument = 4,
    NotFound = 5,
    TypeMismatch = 6,
    AlreadyExists = 7,
    PermissionDenied = 8,
    Unsupported = 9,
    Timeout = 10,
    Cancelled = 11,
    IoError = 12,
    Unavailable = 13,
    ConfigConflict = 14,
    InvalidContext = 15,
    PartialFailure = 16,
    DependencyFailed = 17,
    DmaUnreachable = 18,
    AlignmentError = 19,
    NoMedia = 20,
    MediaChanged = 21,
    Disconnected = 22
}

/// <summary>
/// Diagnostic error domains mirroring C <c>os_error_domain</c> in <c>nuttx/typed/types.h</c>.
/// </summary>
public enum OsErrorDomain : byte
{
    None = 0,
    Core = 1,
    Can = 2,
    Spi = 3,
    I2c = 4,
    Uart = 5,
    Gpio = 6,
    Timer = 7,
    Pwm = 8,
    Adc = 9,
    Dac = 10,
    Storage = 11,
    Net = 12,
    Usb = 13,
    Rtc = 14,
    Wdt = 15,
    Crc = 16,
    Memory = 17,
    Platform = 18,
    Display = 19,
    Gfx2d = 20,
    Jpeg = 21,
    Input = 22,
    Rng = 23
}

/// <summary>
/// Blittable 8-byte result value mirroring C <c>os_result</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct OsResult : IEquatable<OsResult>
{
    public readonly OsStatusCode Code;
    public readonly OsErrorDomain Domain;
    public readonly byte Flags;
    public readonly uint Detail;

    public OsResult(OsStatusCode code, OsErrorDomain domain = OsErrorDomain.Core, byte flags = 0, uint detail = 0)
    {
        Code = code;
        Domain = domain;
        Flags = flags;
        Detail = detail;
    }

    public static OsResult Ok => default;

    public bool IsOk => Code == OsStatusCode.Ok;

    public bool IsFailed => Code != OsStatusCode.Ok;

    public void ThrowIfFailed(string? operation = null)
    {
        if (Code != OsStatusCode.Ok)
        {
            throw new OsException(this, operation);
        }
    }

    internal static OsResult FromError(OsStatusCode code, OsErrorDomain domain = OsErrorDomain.Core, uint detail = 0)
        => new(code, domain, 0, detail);

    public bool Equals(OsResult other)
        => Code == other.Code && Domain == other.Domain && Flags == other.Flags && Detail == other.Detail;

    public override bool Equals(object? obj)
        => obj is OsResult other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(Code, Domain, Flags, Detail);

    public static bool operator ==(OsResult left, OsResult right) => left.Equals(right);

    public static bool operator !=(OsResult left, OsResult right) => !left.Equals(right);

    public override string ToString()
        => IsOk
            ? "OsResult(Ok)"
            : $"OsResult({Code}, Domain={Domain}, Flags=0x{Flags:X2}, Detail=0x{Detail:X8})";
}
