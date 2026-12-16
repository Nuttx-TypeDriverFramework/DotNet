using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

public enum DacOutputMode : byte
{
    Buffered = 0,
    Unbuffered = 1,
    InternalOnly = 2,
    InternalSampleHold = 3
}

public enum DacStreamMode : uint
{
    OneShot = 0u,
    Circular = 1u
}

public enum DacStreamState : byte
{
    Idle = 0,
    Running = 1,
    Halted = 2
}

[Flags]
public enum DacCapabilities : uint
{
    None = 0u,
    Readback = 1u << 0,
    DualSync = 1u << 1,
    SelfCalibrate = 1u << 2,
    DmaStream = 1u << 3,
    DualStream = 1u << 4,
    UnderrunDetect = 1u << 5
}

[Flags]
public enum DacEventMask : uint
{
    None = 0u,
    HalfComplete = 1u << 0,
    Complete = 1u << 1,
    Underrun = 1u << 2,
    DmaError = 1u << 3,
    All = HalfComplete | Complete | Underrun | DmaError
}

public enum DacErrorDetail : uint
{
    None = 0u,
    Underrun = 1u,
    DmaError = 2u,
    CalibrateFail = 3u,
    TriggerFault = 4u,
    SampleHoldClockFault = 5u,
    HwFault = 6u
}

/// <summary>
/// Exact 28-byte static DAC capability &amp; topology snapshot mirroring C <c>os_dac_info</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct DacInfo : IEquatable<DacInfo>
{
    public readonly DacCapabilities Capabilities;
    public readonly uint FullScaleCode;
    public readonly uint VrefMillivolts;
    public readonly uint StreamSampleHz;
    public readonly uint MaxStreamSamples;
    public readonly byte ResolutionBits;
    public readonly byte ChannelCount;
    public readonly byte StreamChannelMask;
    public readonly byte DmaAlignBytes;
    private readonly DacOutputMode _outputMode0;
    private readonly DacOutputMode _outputMode1;
    private readonly DacOutputMode _outputMode2;
    private readonly DacOutputMode _outputMode3;

    public DacOutputMode GetOutputMode(int channel) => channel switch
    {
        0 => _outputMode0,
        1 => _outputMode1,
        2 => _outputMode2,
        3 => _outputMode3,
        _ => throw new ArgumentOutOfRangeException(
            nameof(channel),
            $"Channel index must be in [0, {DacDevice.MaxChannels - 1}].")
    };

    public bool Equals(DacInfo other)
        => Capabilities == other.Capabilities
           && FullScaleCode == other.FullScaleCode
           && VrefMillivolts == other.VrefMillivolts
           && StreamSampleHz == other.StreamSampleHz
           && MaxStreamSamples == other.MaxStreamSamples
           && ResolutionBits == other.ResolutionBits
           && ChannelCount == other.ChannelCount
           && StreamChannelMask == other.StreamChannelMask
           && DmaAlignBytes == other.DmaAlignBytes
           && _outputMode0 == other._outputMode0
           && _outputMode1 == other._outputMode1
           && _outputMode2 == other._outputMode2
           && _outputMode3 == other._outputMode3;

    public override bool Equals(object? obj) => obj is DacInfo other && Equals(other);

    public override int GetHashCode()
    {
        HashCode hc = default;
        hc.Add(Capabilities);
        hc.Add(FullScaleCode);
        hc.Add(VrefMillivolts);
        hc.Add(StreamSampleHz);
        hc.Add(MaxStreamSamples);
        hc.Add(ResolutionBits);
        hc.Add(ChannelCount);
        hc.Add(StreamChannelMask);
        hc.Add(DmaAlignBytes);
        hc.Add(_outputMode0);
        hc.Add(_outputMode1);
        hc.Add(_outputMode2);
        hc.Add(_outputMode3);
        return hc.ToHashCode();
    }

    public static bool operator ==(DacInfo left, DacInfo right) => left.Equals(right);

    public static bool operator !=(DacInfo left, DacInfo right) => !left.Equals(right);

    public override string ToString()
        => $"DacInfo({ResolutionBits}b, Ch={ChannelCount}, Vref={VrefMillivolts}mV, StreamHz={StreamSampleHz}, Caps={Capabilities})";
}

/// <summary>
/// Exact 40-byte dynamic DAC telemetry snapshot mirroring C <c>os_dac_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct DacState : IEquatable<DacState>
{
    public readonly ulong SingleWriteCount;
    public readonly ulong StreamHalfCount;
    public readonly ulong StreamFullCount;
    public readonly uint UnderrunCount;
    public readonly uint DmaErrorCount;
    public readonly uint CalibrationCount;
    public readonly byte CalibratedMask;
    public readonly DacStreamState StreamState;
    private readonly byte _streamCircular;
    private readonly byte _streamDual;

    public bool StreamCircular => _streamCircular != 0;

    public bool StreamDual => _streamDual != 0;

    public bool Equals(DacState other)
        => SingleWriteCount == other.SingleWriteCount
           && StreamHalfCount == other.StreamHalfCount
           && StreamFullCount == other.StreamFullCount
           && UnderrunCount == other.UnderrunCount
           && DmaErrorCount == other.DmaErrorCount
           && CalibrationCount == other.CalibrationCount
           && CalibratedMask == other.CalibratedMask
           && StreamState == other.StreamState
           && _streamCircular == other._streamCircular
           && _streamDual == other._streamDual;

    public override bool Equals(object? obj) => obj is DacState other && Equals(other);

    public override int GetHashCode()
    {
        HashCode hc = default;
        hc.Add(SingleWriteCount);
        hc.Add(StreamHalfCount);
        hc.Add(StreamFullCount);
        hc.Add(UnderrunCount);
        hc.Add(DmaErrorCount);
        hc.Add(CalibrationCount);
        hc.Add(CalibratedMask);
        hc.Add(StreamState);
        hc.Add(_streamCircular);
        hc.Add(_streamDual);
        return hc.ToHashCode();
    }

    public static bool operator ==(DacState left, DacState right) => left.Equals(right);

    public static bool operator !=(DacState left, DacState right) => !left.Equals(right);

    public override string ToString()
        => $"DacState(Stream={StreamState}, Writes={SingleWriteCount}, Half={StreamHalfCount}, Full={StreamFullCount})";
}

internal interface IDacStreamPin
{
    void Unpin();
}

/// <summary>
/// Abstract 3-state Fail-Closed base class for DMA-reachable DAC waveform buffers.
/// Retains native ownership when the buffer is pinned by an active DMA stream or when native release
/// fails (e.g. <c>OS_BUSY</c>), allowing callers to stop the stream and retry disposal safely.
/// </summary>
public abstract unsafe class DacStreamBufferBase<TSample> : IDisposable, IDacStreamPin
    where TSample : unmanaged
{
    private const int StateAlive = 0;
    private const int StateDisposing = 1;
    private const int StateDisposed = 2;

    private readonly object _gate = new();
    private nint _ptr;
    private readonly int _length;
    private int _state;
    private int _pinCount;

    private protected DacStreamBufferBase(nint ptr, int length)
    {
        if (ptr == 0)
        {
            throw new ArgumentException("Native buffer address must be non-zero.", nameof(ptr));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);
        _ptr = ptr;
        _length = length;
        _state = StateAlive;
    }

    ~DacStreamBufferBase()
    {
        _ = ReleaseCore(suppressFinalize: false);
    }

    public nint NativeAddress => Volatile.Read(ref _state) == StateAlive ? Volatile.Read(ref _ptr) : 0;

    public int Length => _length;

    public bool IsDisposed => Volatile.Read(ref _state) == StateDisposed;

    public Span<TSample> AsSpan()
        => new((void*)GetAddressOrThrow(), _length);

    public ReadOnlySpan<TSample> AsReadOnlySpan()
        => new((void*)GetAddressOrThrow(), _length);

    public OsResult TryDispose()
        => ReleaseCore(suppressFinalize: true);

    public void Dispose()
    {
        _ = ReleaseCore(suppressFinalize: true);
    }

    internal nint GetAddressOrThrow()
    {
        nint addr = NativeAddress;
        if (addr == 0)
        {
            throw new ObjectDisposedException(GetType().Name);
        }

        return addr;
    }

    internal bool TryPin(out nint address)
    {
        lock (_gate)
        {
            if (_state != StateAlive || _ptr == 0 || _pinCount == int.MaxValue)
            {
                address = 0;
                return false;
            }

            _pinCount++;
            address = _ptr;
            return true;
        }
    }

    void IDacStreamPin.Unpin()
    {
        lock (_gate)
        {
            if (_pinCount > 0)
            {
                _pinCount--;
            }
        }
    }

    private protected abstract OsResult ReleaseNative(nint ptr);

    private OsResult ReleaseCore(bool suppressFinalize)
    {
        lock (_gate)
        {
            if (_state == StateDisposed)
            {
                return OsResult.Ok;
            }

            if (_state == StateDisposing || _pinCount > 0)
            {
                return OsResult.FromError(OsStatusCode.Busy, OsErrorDomain.Dac);
            }

            nint addr = _ptr;
            if (addr == 0)
            {
                Volatile.Write(ref _state, StateDisposed);
                if (suppressFinalize)
                {
                    GC.SuppressFinalize(this);
                }

                return OsResult.Ok;
            }

            Volatile.Write(ref _state, StateDisposing);
            OsResult res;
            try
            {
                res = ReleaseNative(addr);
            }
            catch
            {
                Volatile.Write(ref _state, StateAlive);
                throw;
            }

            if (res.IsOk || res.Code == OsStatusCode.NotFound)
            {
                Volatile.Write(ref _ptr, 0);
                Volatile.Write(ref _state, StateDisposed);
                if (suppressFinalize)
                {
                    GC.SuppressFinalize(this);
                }
            }
            else
            {
                Volatile.Write(ref _state, StateAlive);
            }

            return res;
        }
    }
}

/// <summary>
/// Exclusively owns a DMA-reachable cache-line-aligned 16-bit DAC waveform buffer
/// allocated via <c>os_dac_stream_alloc_u16</c>.
/// Caller MUST stop the active DAC stream before disposing this buffer.
/// </summary>
public sealed unsafe class DacStreamBufferU16 : DacStreamBufferBase<ushort>
{
    internal DacStreamBufferU16(ushort* ptr, int length)
        : base((nint)ptr, length)
    {
    }

    private protected override OsResult ReleaseNative(nint ptr)
        => NativeDac.StreamFreeU16((ushort*)ptr);
}

/// <summary>
/// Exclusively owns a DMA-reachable cache-line-aligned dual-channel packed 32-bit DAC waveform buffer
/// allocated via <c>os_dac_stream_alloc_dual</c>.
/// Caller MUST stop the active DAC stream before disposing this buffer.
/// </summary>
public sealed unsafe class DacStreamBufferDual : DacStreamBufferBase<uint>
{
    internal DacStreamBufferDual(uint* ptr, int length)
        : base((nint)ptr, length)
    {
    }

    private protected override OsResult ReleaseNative(nint ptr)
        => NativeDac.StreamFreeDual((uint*)ptr);
}

/// <summary>
/// Managed wrapper for a NuttX Typed DAC session (<c>os_dac</c>).
/// Subscribe to DMA streaming events via
/// <see cref="OsWaitset.Bind(DacDevice, DacEventMask, ulong, WaitsetFlags)"/>.
/// </summary>
public sealed unsafe class DacDevice : TypedDeviceBase
{
    public const int MaxChannels = 4;

    private readonly object _streamLock = new();
    private object? _activeStreamBuffer;
    private ulong _streamGen;

    private DacDevice(uint handle)
        : base(handle)
    {
    }

    public static DacErrorDetail GetErrorDetail(OsResult result)
        => result.Domain == OsErrorDomain.Dac
            ? (DacErrorDetail)result.Detail
            : DacErrorDetail.None;

    public static uint PackDualU16(ushort ch0Code, ushort ch1Code)
        => ((uint)ch1Code << 16) | ch0Code;

    public static uint PackDual12Bit(ushort ch0Code, ushort ch1Code)
        => PackDualU16((ushort)(ch0Code & 0x0FFFu), (ushort)(ch1Code & 0x0FFFu));

    public static OsResult TryOpen(string path, out DacDevice? device)
        => DeviceOpenHelper.TryOpenPath(path, OsErrorDomain.Dac, &NativeDac.OpenPath, &NativeDac.Close, static h => new DacDevice(h), out device);

    public static DacDevice Open(string path)
        => DeviceOpenHelper.OpenPath(path, OsErrorDomain.Dac, &NativeDac.OpenPath, &NativeDac.Close, static h => new DacDevice(h));

    public static OsResult TryOpenAlias(string alias, out DacDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(alias, optional, OsErrorDomain.Dac, &NativeDac.Open, &NativeDac.Close, static h => new DacDevice(h), out device);

    public static DacDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(alias, OsErrorDomain.Dac, &NativeDac.Open, &NativeDac.Close, static h => new DacDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out DacDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(descriptor, OsFamilyKind.Dac, OsErrorDomain.Dac, &NativeDac.OpenDevice, &NativeDac.Close, static h => new DacDevice(h), out device);

    public static DacDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(descriptor, OsFamilyKind.Dac, OsErrorDomain.Dac, &NativeDac.OpenDevice, &NativeDac.Close, static h => new DacDevice(h));

    public OsResult TryWriteRaw(byte channel, uint rawCode)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Dac);
        }

        return NativeDac.WriteRaw(handle, channel, rawCode);
    }

    public void WriteRaw(byte channel, uint rawCode)
    {
        _ = GetHandleOrThrow();
        TryWriteRaw(channel, rawCode).ThrowIfFailed("DacDevice.WriteRaw");
    }

    public OsResult TryWriteMillivolts(byte channel, uint millivolts)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Dac);
        }

        return NativeDac.WriteMv(handle, channel, millivolts);
    }

    public void WriteMillivolts(byte channel, uint millivolts)
    {
        _ = GetHandleOrThrow();
        TryWriteMillivolts(channel, millivolts).ThrowIfFailed("DacDevice.WriteMillivolts");
    }

    public OsResult TryWriteDualRaw(uint raw0, uint raw1)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Dac);
        }

        return NativeDac.WriteDualRaw(handle, raw0, raw1);
    }

    public void WriteDualRaw(uint raw0, uint raw1)
    {
        _ = GetHandleOrThrow();
        TryWriteDualRaw(raw0, raw1).ThrowIfFailed("DacDevice.WriteDualRaw");
    }

    public OsResult TryWriteDualMillivolts(uint mv0, uint mv1)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Dac);
        }

        return NativeDac.WriteDualMv(handle, mv0, mv1);
    }

    public void WriteDualMillivolts(uint mv0, uint mv1)
    {
        _ = GetHandleOrThrow();
        TryWriteDualMillivolts(mv0, mv1).ThrowIfFailed("DacDevice.WriteDualMillivolts");
    }

    public OsResult TryReadOutputRaw(byte channel, out uint rawCode)
    {
        rawCode = 0u;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Dac);
        }

        uint raw = 0u;
        OsResult res = NativeDac.ReadOutputRaw(handle, channel, &raw);
        if (res.IsOk)
        {
            rawCode = raw;
        }

        return res;
    }

    public uint ReadOutputRaw(byte channel)
    {
        _ = GetHandleOrThrow();
        TryReadOutputRaw(channel, out uint rawCode).ThrowIfFailed("DacDevice.ReadOutputRaw");
        return rawCode;
    }

    public OsResult TryCalibrate(OsDeadline deadline)
        => TryInvokeWithDeadline(OsErrorDomain.Dac, &NativeDac.Calibrate, deadline);

    public OsResult TryCalibrate()
        => TryCalibrate(OsDeadline.Infinite);

    public void Calibrate(OsDeadline deadline)
        => InvokeWithDeadline(&NativeDac.Calibrate, deadline, "DacDevice.Calibrate");

    public void Calibrate()
        => Calibrate(OsDeadline.Infinite);

    public OsResult TryAllocateStreamBufferU16(int sampleCount, out DacStreamBufferU16? buffer)
    {
        buffer = null;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Dac);
        }

        if (sampleCount <= 0)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Dac);
        }

        ushort* ptr = null;
        OsResult res = NativeDac.StreamAllocU16(handle, (uint)sampleCount, &ptr);
        if (res.IsFailed || ptr == null)
        {
            return res.IsFailed ? res : OsResult.FromError(OsStatusCode.NoMemory, OsErrorDomain.Dac);
        }

        try
        {
            buffer = new DacStreamBufferU16(ptr, sampleCount);
        }
        catch
        {
            _ = NativeDac.StreamFreeU16(ptr);
            throw;
        }

        return OsResult.Ok;
    }

    public DacStreamBufferU16 AllocateStreamBufferU16(int sampleCount)
    {
        _ = GetHandleOrThrow();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleCount);
        TryAllocateStreamBufferU16(sampleCount, out DacStreamBufferU16? buffer)
            .ThrowIfFailed("DacDevice.AllocateStreamBufferU16");
        return buffer!;
    }

    public OsResult TryAllocateStreamBufferDual(int frameCount, out DacStreamBufferDual? buffer)
    {
        buffer = null;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Dac);
        }

        if (frameCount <= 0)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Dac);
        }

        uint* ptr = null;
        OsResult res = NativeDac.StreamAllocDual(handle, (uint)frameCount, &ptr);
        if (res.IsFailed || ptr == null)
        {
            return res.IsFailed ? res : OsResult.FromError(OsStatusCode.NoMemory, OsErrorDomain.Dac);
        }

        try
        {
            buffer = new DacStreamBufferDual(ptr, frameCount);
        }
        catch
        {
            _ = NativeDac.StreamFreeDual(ptr);
            throw;
        }

        return OsResult.Ok;
    }

    public DacStreamBufferDual AllocateStreamBufferDual(int frameCount)
    {
        _ = GetHandleOrThrow();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frameCount);
        TryAllocateStreamBufferDual(frameCount, out DacStreamBufferDual? buffer)
            .ThrowIfFailed("DacDevice.AllocateStreamBufferDual");
        return buffer!;
    }

    public OsResult TryStartStreamU16(
        byte channel,
        DacStreamBufferU16 buffer,
        DacStreamMode mode,
        int? sampleCount = null)
    {
        if (!TryGetHandle(out _))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Dac);
        }

        if (buffer is null)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Dac);
        }

        int count = sampleCount ?? buffer.Length;
        if (count <= 0 || count > buffer.Length || !buffer.TryPin(out nint addr))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Dac);
        }

        return StartStreamCore(dual: false, channel, addr, (uint)count, mode, buffer);
    }

    public void StartStreamU16(
        byte channel,
        DacStreamBufferU16 buffer,
        DacStreamMode mode,
        int? sampleCount = null)
    {
        _ = GetHandleOrThrow();
        ArgumentNullException.ThrowIfNull(buffer);
        _ = buffer.GetAddressOrThrow();
        TryStartStreamU16(channel, buffer, mode, sampleCount).ThrowIfFailed("DacDevice.StartStreamU16");
    }

    public OsResult TryStartStreamU16(
        byte channel,
        NativeBuffer buffer,
        DacStreamMode mode,
        int? sampleCount = null)
        => TryStartStreamFromNativeBuffer(dual: false, channel, buffer, sizeof(ushort), mode, sampleCount);

    public void StartStreamU16(
        byte channel,
        NativeBuffer buffer,
        DacStreamMode mode,
        int? sampleCount = null)
    {
        _ = GetHandleOrThrow();
        ArgumentNullException.ThrowIfNull(buffer);
        _ = buffer.GetAddressOrThrow();
        TryStartStreamU16(channel, buffer, mode, sampleCount).ThrowIfFailed("DacDevice.StartStreamU16");
    }

    public OsResult TryStartStreamU16(
        byte channel,
        nint samplesAddress,
        uint sampleCount,
        DacStreamMode mode)
    {
        if (!TryGetHandle(out _))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Dac);
        }

        if (samplesAddress == 0)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Dac);
        }

        return StartStreamCore(dual: false, channel, samplesAddress, sampleCount, mode, ownerBuffer: null);
    }

    public void StartStreamU16(
        byte channel,
        nint samplesAddress,
        uint sampleCount,
        DacStreamMode mode)
    {
        _ = GetHandleOrThrow();
        TryStartStreamU16(channel, samplesAddress, sampleCount, mode)
            .ThrowIfFailed("DacDevice.StartStreamU16");
    }

    public OsResult TryStartStreamDual(
        DacStreamBufferDual buffer,
        DacStreamMode mode,
        int? frameCount = null)
    {
        if (!TryGetHandle(out _))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Dac);
        }

        if (buffer is null)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Dac);
        }

        int count = frameCount ?? buffer.Length;
        if (count <= 0 || count > buffer.Length || !buffer.TryPin(out nint addr))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Dac);
        }

        return StartStreamCore(dual: true, channel: 0, addr, (uint)count, mode, buffer);
    }

    public void StartStreamDual(
        DacStreamBufferDual buffer,
        DacStreamMode mode,
        int? frameCount = null)
    {
        _ = GetHandleOrThrow();
        ArgumentNullException.ThrowIfNull(buffer);
        _ = buffer.GetAddressOrThrow();
        TryStartStreamDual(buffer, mode, frameCount).ThrowIfFailed("DacDevice.StartStreamDual");
    }

    public OsResult TryStartStreamDual(
        NativeBuffer buffer,
        DacStreamMode mode,
        int? frameCount = null)
        => TryStartStreamFromNativeBuffer(dual: true, channel: 0, buffer, sizeof(uint), mode, frameCount);

    public void StartStreamDual(
        NativeBuffer buffer,
        DacStreamMode mode,
        int? frameCount = null)
    {
        _ = GetHandleOrThrow();
        ArgumentNullException.ThrowIfNull(buffer);
        _ = buffer.GetAddressOrThrow();
        TryStartStreamDual(buffer, mode, frameCount).ThrowIfFailed("DacDevice.StartStreamDual");
    }

    public OsResult TryStartStreamDual(
        nint packedSamplesAddress,
        uint frameCount,
        DacStreamMode mode)
    {
        if (!TryGetHandle(out _))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Dac);
        }

        if (packedSamplesAddress == 0)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Dac);
        }

        return StartStreamCore(dual: true, channel: 0, packedSamplesAddress, frameCount, mode, ownerBuffer: null);
    }

    public void StartStreamDual(
        nint packedSamplesAddress,
        uint frameCount,
        DacStreamMode mode)
    {
        _ = GetHandleOrThrow();
        TryStartStreamDual(packedSamplesAddress, frameCount, mode)
            .ThrowIfFailed("DacDevice.StartStreamDual");
    }

    public OsResult TryCommitStreamRegion(uint sampleOffset, uint sampleCount)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Dac);
        }

        return NativeDac.StreamCommitRegion(handle, sampleOffset, sampleCount);
    }

    public void CommitStreamRegion(uint sampleOffset, uint sampleCount)
    {
        _ = GetHandleOrThrow();
        TryCommitStreamRegion(sampleOffset, sampleCount).ThrowIfFailed("DacDevice.CommitStreamRegion");
    }

    public OsResult TryStopStream(OsDeadline deadline)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Dac);
        }

        ulong gen;
        lock (_streamLock)
        {
            gen = _streamGen;
        }

        OsResult res = NativeDac.StreamStop(handle, deadline);
        if (res.IsOk)
        {
            object? toUnpin = null;
            lock (_streamLock)
            {
                bool shouldUnpin = _streamGen == gen;
                if (!shouldUnpin && _activeStreamBuffer is not null)
                {
                    DacState st = default;
                    OsResult stRes = NativeDac.GetState(handle, &st);
                    if (stRes.IsOk && st.StreamState == DacStreamState.Idle)
                    {
                        shouldUnpin = true;
                    }
                }

                if (shouldUnpin)
                {
                    toUnpin = _activeStreamBuffer;
                    _activeStreamBuffer = null;
                    _streamGen++;
                }
            }

            UnpinStreamBuffer(toUnpin);
        }

        return res;
    }

    public OsResult TryStopStream()
        => TryStopStream(OsDeadline.Infinite);

    public void StopStream(OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryStopStream(deadline).ThrowIfFailed("DacDevice.StopStream");
    }

    public void StopStream()
        => StopStream(OsDeadline.Infinite);

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.Dac, &NativeDac.Abort);

    public void Abort()
        => AbortNative(&NativeDac.Abort, "DacDevice.Abort");

    public OsResult TryGetInfo(out DacInfo info)
        => TryQueryNative(OsErrorDomain.Dac, &NativeDac.GetInfo, out info);

    public DacInfo GetInfo()
        => QueryNative<DacInfo>(&NativeDac.GetInfo, "DacDevice.GetInfo");

    public OsResult TryGetState(out DacState state)
        => TryQueryNative(OsErrorDomain.Dac, &NativeDac.GetState, out state);

    public DacState GetState()
        => QueryNative<DacState>(&NativeDac.GetState, "DacDevice.GetState");

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
    {
        OsResult res = NativeDac.Close(handle, deadline);
        if (res.IsOk)
        {
            object? previous;
            lock (_streamLock)
            {
                previous = _activeStreamBuffer;
                _activeStreamBuffer = null;
                _streamGen++;
            }

            UnpinStreamBuffer(previous);
        }

        return res;
    }

    private OsResult TryStartStreamFromNativeBuffer(
        bool dual,
        byte channel,
        NativeBuffer buffer,
        int sampleSizeBytes,
        DacStreamMode mode,
        int? countOverride)
    {
        if (!TryGetHandle(out _))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Dac);
        }

        if (buffer is null)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Dac);
        }

        int maxCount = buffer.Length / sampleSizeBytes;
        int count = countOverride ?? maxCount;
        if (count <= 0 || count > maxCount || !buffer.TryPin(out nint addr))
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Dac);
        }

        return StartStreamCore(dual, channel, addr, (uint)count, mode, buffer);
    }

    private OsResult StartStreamCore(
        bool dual,
        byte channel,
        nint samplesAddress,
        uint count,
        DacStreamMode mode,
        object? ownerBuffer)
    {
        bool started = false;
        object? replaced = null;
        try
        {
            lock (_streamLock)
            {
                if (!TryGetHandle(out uint handle))
                {
                    return DeviceOpenHelper.DisposedResult(OsErrorDomain.Dac);
                }

                OsResult res = dual
                    ? NativeDac.StreamStartDual(handle, (uint*)samplesAddress, count, mode)
                    : NativeDac.StreamStartU16(handle, channel, (ushort*)samplesAddress, count, mode);
                if (res.IsOk)
                {
                    replaced = _activeStreamBuffer;
                    _activeStreamBuffer = ownerBuffer;
                    _streamGen++;
                    started = true;
                }

                GC.KeepAlive(ownerBuffer);
                return res;
            }
        }
        finally
        {
            if (started)
            {
                UnpinStreamBuffer(replaced);
            }
            else
            {
                UnpinStreamBuffer(ownerBuffer);
            }
        }
    }

    private static void UnpinStreamBuffer(object? buffer)
    {
        switch (buffer)
        {
            case IDacStreamPin pinned:
                pinned.Unpin();
                break;
            case NativeBuffer nativeBuffer:
                nativeBuffer.Unpin();
                break;
        }
    }
}
