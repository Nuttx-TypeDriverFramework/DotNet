using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

[Flags]
public enum CrcCapabilities : uint
{
    None = 0u,
    CustomPoly = 1u << 0,
    CustomInit = 1u << 1,
    ReflectIn = 1u << 2
}

public enum CrcPreset : uint
{
    Crc32Ieee = 1u,
    Crc32cCastagnoli = 2u,
    Crc32Mpeg2 = 3u,
    Crc16Modbus = 4u,
    Crc16CcittFalse = 5u,
    Crc16Xmodem = 6u,
    Crc8Smbus = 7u,
    Crc7Mmc = 8u
}

public enum CrcErrorDetail : uint
{
    None = 0u,
    InvalidPreset = 1u,
    InvalidWidth = 2u,
    EvenPoly = 3u,
    PolyRange = 4u,
    ValueRange = 5u,
    UninitializedStream = 6u,
    UnsupportedFeature = 7u,
    HwFailure = 8u
}

/// <summary>
/// Exact 16-byte blittable CRC specification mirroring C <c>os_crc_config</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly unsafe struct CrcConfig : IEquatable<CrcConfig>
{
    public readonly uint Poly;
    public readonly uint Init;
    public readonly uint XorOut;
    public readonly byte WidthBits;
    private readonly byte _reflectIn;
    private readonly byte _reflectOut;

    public CrcConfig(
        uint poly,
        uint init,
        uint xorOut,
        byte widthBits,
        bool reflectIn,
        bool reflectOut)
    {
        Poly = poly;
        Init = init;
        XorOut = xorOut;
        WidthBits = widthBits;
        _reflectIn = reflectIn ? (byte)1 : (byte)0;
        _reflectOut = reflectOut ? (byte)1 : (byte)0;
    }

    public bool ReflectIn => _reflectIn != 0;

    public bool ReflectOut => _reflectOut != 0;

    public static OsResult TryFromPreset(CrcPreset preset, out CrcConfig config)
    {
        config = default;
        CrcConfig raw = default;
        OsResult res = NativeCrc.ConfigFromPreset((uint)preset, &raw);
        if (res.IsOk)
        {
            config = raw;
        }

        return res;
    }

    public static CrcConfig FromPreset(CrcPreset preset)
    {
        TryFromPreset(preset, out CrcConfig config).ThrowIfFailed($"CrcConfig.FromPreset({preset})");
        return config;
    }

    public bool Equals(CrcConfig other)
        => Poly == other.Poly
           && Init == other.Init
           && XorOut == other.XorOut
           && WidthBits == other.WidthBits
           && ReflectIn == other.ReflectIn
           && ReflectOut == other.ReflectOut;

    public override bool Equals(object? obj) => obj is CrcConfig other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(Poly, Init, XorOut, WidthBits, ReflectIn, ReflectOut);

    public static bool operator ==(CrcConfig left, CrcConfig right) => left.Equals(right);

    public static bool operator !=(CrcConfig left, CrcConfig right) => !left.Equals(right);

    public override string ToString()
        => $"CrcConfig(W={WidthBits}, Poly=0x{Poly:X}, Init=0x{Init:X}, XorOut=0x{XorOut:X}, RefIn={ReflectIn}, RefOut={ReflectOut})";
}

/// <summary>
/// Exact 24-byte blittable static hardware CRC info mirroring C <c>os_crc_info</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct CrcInfo : IEquatable<CrcInfo>
{
    public readonly uint WidthMask;
    public readonly CrcCapabilities Capabilities;
    public readonly uint DefaultPoly;
    public readonly uint DefaultInit;
    public readonly uint ClockHz;
    public readonly uint SliceBytes;

    public bool SupportsWidth(int bits)
        => bits is >= 1 and <= 32 && (WidthMask & (1u << (bits - 1))) != 0u;

    public bool Equals(CrcInfo other)
        => WidthMask == other.WidthMask
           && Capabilities == other.Capabilities
           && DefaultPoly == other.DefaultPoly
           && DefaultInit == other.DefaultInit
           && ClockHz == other.ClockHz
           && SliceBytes == other.SliceBytes;

    public override bool Equals(object? obj) => obj is CrcInfo other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(WidthMask, Capabilities, DefaultPoly, DefaultInit, ClockHz, SliceBytes);

    public static bool operator ==(CrcInfo left, CrcInfo right) => left.Equals(right);

    public static bool operator !=(CrcInfo left, CrcInfo right) => !left.Equals(right);

    public override string ToString()
        => $"CrcInfo(WidthMask=0x{WidthMask:X}, ClockHz={ClockHz}, Slice={SliceBytes}, Caps={Capabilities})";
}

/// <summary>
/// Exact 40-byte blittable runtime CRC telemetry snapshot mirroring C <c>os_crc_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct CrcState : IEquatable<CrcState>
{
    public readonly ulong TotalBytes;
    public readonly ulong OpCount;
    public readonly ulong SliceCount;
    public readonly uint OpenSessions;
    public readonly uint ErrorCount;
    public readonly uint CancelCount;
    public readonly uint TimeoutCount;

    public bool Equals(CrcState other)
        => TotalBytes == other.TotalBytes
           && OpCount == other.OpCount
           && SliceCount == other.SliceCount
           && OpenSessions == other.OpenSessions
           && ErrorCount == other.ErrorCount
           && CancelCount == other.CancelCount
           && TimeoutCount == other.TimeoutCount;

    public override bool Equals(object? obj) => obj is CrcState other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(TotalBytes, OpCount, SliceCount, OpenSessions, ErrorCount, CancelCount, TimeoutCount);

    public static bool operator ==(CrcState left, CrcState right) => left.Equals(right);

    public static bool operator !=(CrcState left, CrcState right) => !left.Equals(right);

    public override string ToString()
        => $"CrcState(Bytes={TotalBytes}, Ops={OpCount}, Sessions={OpenSessions}, Errors={ErrorCount})";
}

/// <summary>
/// Reusable streaming CRC accumulator wrapping the 32-byte native <c>os_crc_stream</c> state.
/// Supports incremental <see cref="Update(ReadOnlySpan{byte})"/> calls, non-destructive
/// <see cref="Finish"/>, and zero-allocation <see cref="Reset()"/> reuse.
/// </summary>
public sealed unsafe class CrcStream
{
    private readonly CrcDevice _device;
    private NativeCrcStream _native;

    internal CrcStream(CrcDevice device, in NativeCrcStream initializedState)
    {
        _device = device;
        _native = initializedState;
    }

    public ulong BytesProcessed => _native.Bytes;

    public CrcConfig Config => _native.Config;

    public OsResult TryUpdate(ReadOnlySpan<byte> data, OsDeadline deadline)
    {
        uint handle = _device.RawHandle;
        if (handle == 0u)
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Crc);
        }

        fixed (NativeCrcStream* streamPtr = &_native)
        fixed (byte* dataPtr = data)
        {
            return NativeCrc.StreamUpdateTimed(handle, streamPtr, dataPtr, (nuint)data.Length, deadline);
        }
    }

    public OsResult TryUpdate(ReadOnlySpan<byte> data)
        => TryUpdate(data, OsDeadline.Infinite);

    public void Update(ReadOnlySpan<byte> data, OsDeadline deadline)
    {
        _ = _device.GetActiveHandleOrThrow();
        TryUpdate(data, deadline).ThrowIfFailed("CrcStream.Update");
    }

    public void Update(ReadOnlySpan<byte> data) => Update(data, OsDeadline.Infinite);

    public OsResult TryFinish(out uint crc)
    {
        crc = 0u;
        uint value = 0u;
        fixed (NativeCrcStream* streamPtr = &_native)
        {
            OsResult res = NativeCrc.StreamFinish(streamPtr, &value);
            if (res.IsOk)
            {
                crc = value;
            }

            return res;
        }
    }

    public uint Finish()
    {
        TryFinish(out uint crc).ThrowIfFailed("CrcStream.Finish");
        return crc;
    }

    public OsResult TryReset()
    {
        CrcConfig cfg = _native.Config;
        return TryReset(in cfg);
    }

    public void Reset() => TryReset().ThrowIfFailed("CrcStream.Reset");

    public OsResult TryReset(in CrcConfig config)
    {
        CrcConfig copy = config;
        NativeCrcStream reinit = default;
        OsResult res = NativeCrc.StreamInit(&reinit, &copy);
        if (res.IsOk)
        {
            _native = reinit;
        }

        return res;
    }

    public void Reset(in CrcConfig config) => TryReset(in config).ThrowIfFailed("CrcStream.Reset");

    public OsResult TryReset(CrcPreset preset)
    {
        OsResult cfgRes = CrcConfig.TryFromPreset(preset, out CrcConfig cfg);
        if (cfgRes.IsFailed)
        {
            return cfgRes;
        }

        return TryReset(in cfg);
    }

    public void Reset(CrcPreset preset) => TryReset(preset).ThrowIfFailed($"CrcStream.Reset({preset})");
}

/// <summary>
/// Managed wrapper for a NuttX Typed Hardware CRC accelerator (<c>os_crc</c>).
/// Supports one-shot computation and preemption-sliced streaming via <see cref="CrcStream"/>.
/// </summary>
public sealed unsafe class CrcDevice : TypedDeviceBase
{
    private CrcDevice(uint handle)
        : base(handle)
    {
    }

    internal uint GetActiveHandleOrThrow() => GetHandleOrThrow();

    public static CrcErrorDetail GetErrorDetail(OsResult result)
        => result.Domain == OsErrorDomain.Crc ? (CrcErrorDetail)result.Detail : CrcErrorDetail.None;

    public static OsResult TryOpen(string path, out CrcDevice? device)
        => DeviceOpenHelper.TryOpenPath(
            path,
            OsErrorDomain.Crc,
            &NativeCrc.OpenPath,
            &NativeCrc.Close,
            static h => new CrcDevice(h),
            out device);

    public static CrcDevice Open(string path)
        => DeviceOpenHelper.OpenPath(
            path,
            OsErrorDomain.Crc,
            &NativeCrc.OpenPath,
            &NativeCrc.Close,
            static h => new CrcDevice(h));

    public static OsResult TryOpenAlias(string alias, out CrcDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(
            alias,
            optional,
            OsErrorDomain.Crc,
            &NativeCrc.Open,
            &NativeCrc.Close,
            static h => new CrcDevice(h),
            out device);

    public static CrcDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(
            alias,
            OsErrorDomain.Crc,
            &NativeCrc.Open,
            &NativeCrc.Close,
            static h => new CrcDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out CrcDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(
            descriptor,
            OsFamilyKind.Crc,
            OsErrorDomain.Crc,
            &NativeCrc.OpenDevice,
            &NativeCrc.Close,
            static h => new CrcDevice(h),
            out device);

    public static CrcDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(
            descriptor,
            OsFamilyKind.Crc,
            OsErrorDomain.Crc,
            &NativeCrc.OpenDevice,
            &NativeCrc.Close,
            static h => new CrcDevice(h));

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.Crc, &NativeCrc.Abort);

    public void Abort()
        => AbortNative(&NativeCrc.Abort, "CrcDevice.Abort");

    public OsResult TryGetInfo(out CrcInfo info)
        => TryQueryNative(OsErrorDomain.Crc, &NativeCrc.GetInfo, out info);

    public CrcInfo GetInfo()
        => QueryNative<CrcInfo>(&NativeCrc.GetInfo, "CrcDevice.GetInfo");

    public OsResult TryGetState(out CrcState state)
        => TryQueryNative(OsErrorDomain.Crc, &NativeCrc.GetState, out state);

    public CrcState GetState()
        => QueryNative<CrcState>(&NativeCrc.GetState, "CrcDevice.GetState");

    public OsResult TryCompute(in CrcConfig config, ReadOnlySpan<byte> data, OsDeadline deadline, out uint crc)
    {
        crc = 0u;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Crc);
        }

        CrcConfig copy = config;
        uint value = 0u;
        fixed (byte* dataPtr = data)
        {
            OsResult res = NativeCrc.ComputeTimed(handle, &copy, dataPtr, (nuint)data.Length, &value, deadline);
            if (res.IsOk)
            {
                crc = value;
            }

            return res;
        }
    }

    public OsResult TryCompute(in CrcConfig config, ReadOnlySpan<byte> data, out uint crc)
        => TryCompute(in config, data, OsDeadline.Infinite, out crc);

    public uint Compute(in CrcConfig config, ReadOnlySpan<byte> data, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryCompute(in config, data, deadline, out uint crc).ThrowIfFailed("CrcDevice.Compute");
        return crc;
    }

    public uint Compute(in CrcConfig config, ReadOnlySpan<byte> data)
        => Compute(in config, data, OsDeadline.Infinite);

    public OsResult TryCompute(CrcPreset preset, ReadOnlySpan<byte> data, OsDeadline deadline, out uint crc)
    {
        crc = 0u;
        if (!TryGetHandle(out _))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Crc);
        }

        OsResult cfgRes = CrcConfig.TryFromPreset(preset, out CrcConfig cfg);
        if (cfgRes.IsFailed)
        {
            return cfgRes;
        }

        return TryCompute(in cfg, data, deadline, out crc);
    }

    public OsResult TryCompute(CrcPreset preset, ReadOnlySpan<byte> data, out uint crc)
        => TryCompute(preset, data, OsDeadline.Infinite, out crc);

    public uint Compute(CrcPreset preset, ReadOnlySpan<byte> data, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryCompute(preset, data, deadline, out uint crc).ThrowIfFailed($"CrcDevice.Compute({preset})");
        return crc;
    }

    public uint Compute(CrcPreset preset, ReadOnlySpan<byte> data)
        => Compute(preset, data, OsDeadline.Infinite);

    public OsResult TryCreateStream(in CrcConfig config, out CrcStream? stream)
    {
        stream = null;
        if (!TryGetHandle(out _))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Crc);
        }

        CrcConfig copy = config;
        NativeCrcStream nativeStream = default;
        OsResult res = NativeCrc.StreamInit(&nativeStream, &copy);
        if (res.IsFailed)
        {
            return res;
        }

        stream = new CrcStream(this, in nativeStream);
        return OsResult.Ok;
    }

    public CrcStream CreateStream(in CrcConfig config)
    {
        _ = GetHandleOrThrow();
        TryCreateStream(in config, out CrcStream? stream).ThrowIfFailed("CrcDevice.CreateStream");
        return stream!;
    }

    public OsResult TryCreateStream(CrcPreset preset, out CrcStream? stream)
    {
        stream = null;
        if (!TryGetHandle(out _))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Crc);
        }

        OsResult cfgRes = CrcConfig.TryFromPreset(preset, out CrcConfig cfg);
        if (cfgRes.IsFailed)
        {
            return cfgRes;
        }

        return TryCreateStream(in cfg, out stream);
    }

    public CrcStream CreateStream(CrcPreset preset)
    {
        _ = GetHandleOrThrow();
        TryCreateStream(preset, out CrcStream? stream).ThrowIfFailed($"CrcDevice.CreateStream({preset})");
        return stream!;
    }

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeCrc.Close(handle, deadline);
}
