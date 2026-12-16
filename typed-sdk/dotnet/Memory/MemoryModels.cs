using System.Runtime.InteropServices;

namespace NuttX.Typed;

[Flags]
public enum MemoryAccess : byte
{
    None = 0,
    Read = 1 << 0,
    Write = 1 << 1,
    ReadWrite = Read | Write,
    Execute = 1 << 2
}

public enum CachePolicy : byte
{
    None = 0,
    WriteThrough = 1,
    WriteBack = 2
}

public readonly record struct MemoryWindowInfo(
    string Name,
    nuint CpuBase,
    nuint DmaBase,
    nuint Size,
    ulong MasterMask,
    MemoryAccess Access,
    CachePolicy CachePolicy,
    ushort CacheLineBytes);

public enum MemoryHeapTier : byte
{
    OnChipFast = 0,
    ExternalBulk = 1,
    OnChipDedicated = 2
}

public enum MemoryAllocPolicy : uint
{
    Fast = 0,
    Large = 1
}

public enum DmaDirection : uint
{
    Rx = 1,
    Tx = 2
}

public enum DmaSyncOp : uint
{
    Clean = 1,
    Invalidate = 2,
    CleanInvalidate = 3
}

public readonly record struct MemoryHeapInfo(
    string Name,
    nuint BaseAddress,
    nuint TotalBytes,
    nuint UsedBytes,
    nuint FreeBytes,
    nuint LargestFreeBytes,
    ulong MasterMask,
    uint AllocationCount,
    MemoryHeapTier Preference);

public readonly record struct DmaRangeInfo(
    nuint DmaAddress,
    bool IsCacheable,
    ushort CacheLineBytes,
    string? WindowName);

public enum PixelFormat : uint
{
    None = 0,
    Rgb565 = 1,
    Rgb888 = 2,
    Xrgb8888 = 3,
    Argb8888 = 4,
    Argb1555 = 5,
    Argb4444 = 6,
    A8 = 7,
    Bgr888 = 8,
    Xbgr8888 = 9,
    Abgr8888 = 10
}

public static class PixelFormatExtensions
{
    public static uint BytesPerPixel(this PixelFormat format) => format switch
    {
        PixelFormat.A8 => 1u,
        PixelFormat.Rgb565 or PixelFormat.Argb1555 or PixelFormat.Argb4444 => 2u,
        PixelFormat.Rgb888 or PixelFormat.Bgr888 => 3u,
        PixelFormat.Xrgb8888 or PixelFormat.Argb8888 or PixelFormat.Xbgr8888 or PixelFormat.Abgr8888 => 4u,
        _ => 0u
    };

    public static uint NaturalAlign(this PixelFormat format) => format switch
    {
        PixelFormat.A8 or PixelFormat.Rgb888 or PixelFormat.Bgr888 => 1u,
        PixelFormat.Rgb565 or PixelFormat.Argb1555 or PixelFormat.Argb4444 => 2u,
        PixelFormat.Xrgb8888 or PixelFormat.Argb8888 or PixelFormat.Xbgr8888 or PixelFormat.Abgr8888 => 4u,
        _ => 0u
    };

    public static bool HasAlpha(this PixelFormat format) => format is
        PixelFormat.Argb8888 or
        PixelFormat.Abgr8888 or
        PixelFormat.Argb1555 or
        PixelFormat.Argb4444 or
        PixelFormat.A8;

    public static bool IsAlphaOnly(this PixelFormat format) => format == PixelFormat.A8;

    public static bool IsBgr(this PixelFormat format) => format is
        PixelFormat.Bgr888 or
        PixelFormat.Xbgr8888 or
        PixelFormat.Abgr8888;
}

/// <summary>
/// Blittable 8-byte rectangle mirroring C <c>os_rect</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct OsRect : IEquatable<OsRect>
{
    public readonly ushort X;
    public readonly ushort Y;
    public readonly ushort Width;
    public readonly ushort Height;

    public OsRect(ushort x, ushort y, ushort width, ushort height)
    {
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    public bool Equals(OsRect other)
        => X == other.X && Y == other.Y && Width == other.Width && Height == other.Height;

    public override bool Equals(object? obj) => obj is OsRect other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(X, Y, Width, Height);

    public static bool operator ==(OsRect left, OsRect right) => left.Equals(right);

    public static bool operator !=(OsRect left, OsRect right) => !left.Equals(right);

    public override string ToString() => $"OsRect({X}, {Y}, {Width}x{Height})";
}

/// <summary>
/// Blittable 8-byte pixel surface specification mirroring C <c>os_surface_spec</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct OsSurfaceSpec : IEquatable<OsSurfaceSpec>
{
    public readonly ushort Width;
    public readonly ushort Height;
    public readonly PixelFormat Format;

    public OsSurfaceSpec(ushort width, ushort height, PixelFormat format)
    {
        Width = width;
        Height = height;
        Format = format;
    }

    public bool Equals(OsSurfaceSpec other)
        => Width == other.Width && Height == other.Height && Format == other.Format;

    public override bool Equals(object? obj) => obj is OsSurfaceSpec other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Width, Height, Format);

    public static bool operator ==(OsSurfaceSpec left, OsSurfaceSpec right) => left.Equals(right);

    public static bool operator !=(OsSurfaceSpec left, OsSurfaceSpec right) => !left.Equals(right);

    public override string ToString() => $"OsSurfaceSpec({Width}x{Height}, {Format})";
}

public enum SurfaceDomain : byte
{
    Clean = 0,
    CpuDirty = 1,
    HwDirty = 2,
    Mixed = 3
}

public enum SurfaceMapMode : uint
{
    ReadWrite = 0,
    WriteDiscard = 1
}

public enum SurfaceOwnership : byte
{
    Owned = 0,
    DisplayManaged = 1,
    WrappedWritable = 2,
    WrappedReadOnly = 3
}
