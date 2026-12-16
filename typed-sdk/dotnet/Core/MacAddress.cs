using System.Runtime.InteropServices;

namespace NuttX.Typed;

/// <summary>
/// Immutable 6-byte IEEE 802 MAC address value shared across Ethernet and USB CDC-NCM devices.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct MacAddress : IEquatable<MacAddress>
{
    public const int Length = 6;

    public readonly byte B0;
    public readonly byte B1;
    public readonly byte B2;
    public readonly byte B3;
    public readonly byte B4;
    public readonly byte B5;

    public MacAddress(byte b0, byte b1, byte b2, byte b3, byte b4, byte b5)
    {
        B0 = b0;
        B1 = b1;
        B2 = b2;
        B3 = b3;
        B4 = b4;
        B5 = b5;
    }

    public MacAddress(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != Length)
        {
            throw new ArgumentException($"MAC address must be exactly {Length} bytes.", nameof(bytes));
        }

        B0 = bytes[0];
        B1 = bytes[1];
        B2 = bytes[2];
        B3 = bytes[3];
        B4 = bytes[4];
        B5 = bytes[5];
    }

    public unsafe MacAddress(byte* ptr)
    {
        ArgumentNullException.ThrowIfNull(ptr);
        B0 = ptr[0];
        B1 = ptr[1];
        B2 = ptr[2];
        B3 = ptr[3];
        B4 = ptr[4];
        B5 = ptr[5];
    }

    public void CopyTo(Span<byte> destination)
    {
        if (destination.Length < Length)
        {
            throw new ArgumentException($"Destination span must be at least {Length} bytes.", nameof(destination));
        }

        destination[0] = B0;
        destination[1] = B1;
        destination[2] = B2;
        destination[3] = B3;
        destination[4] = B4;
        destination[5] = B5;
    }

    public byte[] ToArray() => [B0, B1, B2, B3, B4, B5];

    public bool Equals(MacAddress other)
        => B0 == other.B0
           && B1 == other.B1
           && B2 == other.B2
           && B3 == other.B3
           && B4 == other.B4
           && B5 == other.B5;

    public override bool Equals(object? obj) => obj is MacAddress other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(B0, B1, B2, B3, B4, B5);

    public static bool operator ==(MacAddress left, MacAddress right) => left.Equals(right);

    public static bool operator !=(MacAddress left, MacAddress right) => !left.Equals(right);

    public override string ToString()
        => $"{B0:X2}:{B1:X2}:{B2:X2}:{B3:X2}:{B4:X2}:{B5:X2}";
}
