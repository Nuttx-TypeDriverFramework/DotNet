using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

public enum InputKind : byte
{
    None = 0,
    Touch = 1,
    Key = 2,
    Relative = 3
}

[Flags]
public enum InputKindMask : uint
{
    None = 0,
    Touch = 1u << 1,
    Key = 1u << 2,
    Relative = 1u << 3
}

public enum InputAction : byte
{
    None = 0,
    Down = 1,
    Move = 2,
    Up = 3,
    Cancel = 4,
    Repeat = 5,
    Delta = 6
}

[Flags]
public enum InputEventFlags : byte
{
    None = 0,
    FrameEnd = 1 << 0,
    Overflow = 1 << 1
}

[Flags]
public enum InputTransformFlags : byte
{
    None = 0,
    SwapXY = 1 << 0,
    InvertX = 1 << 1,
    InvertY = 1 << 2
}

public enum InputPowerState : uint
{
    Off = 0,
    Active = 1,
    Sleep = 2
}

[Flags]
public enum InputCapabilities : uint
{
    None = 0,
    Touch = 1u << 0,
    MultiTouch = 1u << 1,
    Pressure = 1u << 2,
    Area = 1u << 3,
    Key = 1u << 4,
    Relative = 1u << 5,
    IrqDriven = 1u << 6,
    Sleep = 1u << 7,
    HwReset = 1u << 8
}

[Flags]
public enum InputEventMask : uint
{
    None = 0,
    Data = 1u << 0,
    Overflow = 1u << 1,
    Error = 1u << 2,
    All = Data | Overflow | Error
}

public enum InputErrorDetail : uint
{
    None = 0,
    BusIo = 1,
    BadPacket = 2,
    IdMismatch = 3,
    EsdRecovery = 4,
    GpioFault = 5
}

public enum InputRelativeAxis : ushort
{
    Wheel = 0,
    XY = 1
}

/// <summary>
/// Blittable 24-byte unified input event mirroring C <c>os_input_event</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct InputEvent : IEquatable<InputEvent>
{
    public readonly ulong TimestampUs;
    public readonly uint FrameSequence;
    public readonly short X;
    public readonly short Y;
    public readonly ushort Code;
    public readonly InputKind Kind;
    public readonly InputAction Action;
    public readonly byte Pressure;
    public readonly byte Area;
    public readonly InputEventFlags Flags;
    private readonly byte _reserved;

    public bool IsFrameEnd => (Flags & InputEventFlags.FrameEnd) != 0;

    public bool HadOverflow => (Flags & InputEventFlags.Overflow) != 0;

    public bool Equals(InputEvent other)
        => TimestampUs == other.TimestampUs
           && FrameSequence == other.FrameSequence
           && X == other.X
           && Y == other.Y
           && Code == other.Code
           && Kind == other.Kind
           && Action == other.Action
           && Pressure == other.Pressure
           && Area == other.Area
           && Flags == other.Flags;

    public override bool Equals(object? obj) => obj is InputEvent other && Equals(other);

    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(TimestampUs);
        hash.Add(FrameSequence);
        hash.Add(X);
        hash.Add(Y);
        hash.Add(Code);
        hash.Add(Kind);
        hash.Add(Action);
        hash.Add(Pressure);
        hash.Add(Area);
        hash.Add(Flags);
        return hash.ToHashCode();
    }

    public static bool operator ==(InputEvent left, InputEvent right) => left.Equals(right);

    public static bool operator !=(InputEvent left, InputEvent right) => !left.Equals(right);

    public override string ToString()
        => $"InputEvent({Kind}.{Action}, Code={Code}, Pos=({X},{Y}), Seq={FrameSequence})";
}

/// <summary>
/// Blittable 8-byte active touch contact mirroring C <c>os_input_touch_point</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct InputTouchPoint : IEquatable<InputTouchPoint>
{
    public readonly short X;
    public readonly short Y;
    public readonly byte SlotId;
    public readonly byte Pressure;
    public readonly byte Area;
    private readonly byte _active;

    public bool IsActive => _active != 0;

    public bool Equals(InputTouchPoint other)
        => X == other.X
           && Y == other.Y
           && SlotId == other.SlotId
           && Pressure == other.Pressure
           && Area == other.Area
           && _active == other._active;

    public override bool Equals(object? obj) => obj is InputTouchPoint other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(X, Y, SlotId, Pressure, Area, _active);

    public static bool operator ==(InputTouchPoint left, InputTouchPoint right) => left.Equals(right);

    public static bool operator !=(InputTouchPoint left, InputTouchPoint right) => !left.Equals(right);

    public override string ToString()
        => $"TouchPoint(Slot={SlotId}, Pos=({X},{Y}), Active={IsActive})";
}

/// <summary>
/// Inline fixed-capacity buffer for 10 <see cref="InputTouchPoint"/> entries (80 B).
/// </summary>
[InlineArray(InputDevice.MaxTouchPoints)]
public struct InputTouchPointBuffer
{
    private InputTouchPoint _element0;
}

/// <summary>
/// Atomic 96-byte multi-touch frame snapshot mirroring C <c>os_input_touch_snapshot</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct InputTouchSnapshot
{
    public ulong TimestampUs;
    public uint FrameSequence;
    public byte Count;
    private byte _reserved0;
    private byte _reserved1;
    private byte _reserved2;
    private InputTouchPointBuffer _points;

    public readonly int ActiveCount => Math.Min((int)Count, InputDevice.MaxTouchPoints);

    public readonly InputTouchPoint this[int index]
    {
        get
        {
            if ((uint)index >= InputDevice.MaxTouchPoints)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return _points[index];
        }
    }

    [UnscopedRef]
    public readonly ReadOnlySpan<InputTouchPoint> ActivePoints
        => ((ReadOnlySpan<InputTouchPoint>)_points).Slice(0, ActiveCount);

    [UnscopedRef]
    public readonly ReadOnlySpan<InputTouchPoint> AllPoints
        => (ReadOnlySpan<InputTouchPoint>)_points;

    public readonly InputTouchPoint[] ToArray()
    {
        int count = ActiveCount;
        if (count == 0)
        {
            return Array.Empty<InputTouchPoint>();
        }

        var result = new InputTouchPoint[count];
        for (int i = 0; i < count; i++)
        {
            result[i] = _points[i];
        }

        return result;
    }

    public override readonly string ToString()
        => $"InputTouchSnapshot(Seq={FrameSequence}, Count={ActiveCount}, TsUs={TimestampUs})";
}

/// <summary>
/// Blittable 4-byte coordinate transform descriptor mirroring C <c>os_input_transform</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct InputTransform : IEquatable<InputTransform>
{
    private readonly byte _swapXY;
    private readonly byte _invertX;
    private readonly byte _invertY;
    private readonly byte _reserved;

    public InputTransform(bool swapXY, bool invertX, bool invertY)
    {
        _swapXY = swapXY ? (byte)1 : (byte)0;
        _invertX = invertX ? (byte)1 : (byte)0;
        _invertY = invertY ? (byte)1 : (byte)0;
        _reserved = 0;
    }

    public bool SwapXY => _swapXY != 0;

    public bool InvertX => _invertX != 0;

    public bool InvertY => _invertY != 0;

    public bool Equals(InputTransform other)
        => _swapXY == other._swapXY && _invertX == other._invertX && _invertY == other._invertY;

    public override bool Equals(object? obj) => obj is InputTransform other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_swapXY, _invertX, _invertY);

    public static bool operator ==(InputTransform left, InputTransform right) => left.Equals(right);

    public static bool operator !=(InputTransform left, InputTransform right) => !left.Equals(right);

    public override string ToString()
        => $"InputTransform(SwapXY={SwapXY}, InvertX={InvertX}, InvertY={InvertY})";
}

/// <summary>
/// Immutable 28-byte input controller capability snapshot mirroring C <c>os_input_info</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct InputInfo : IEquatable<InputInfo>
{
    public readonly InputCapabilities Capabilities;
    public readonly InputKindMask Kinds;
    public readonly uint EventQueueCapacity;
    public readonly uint FirmwareVersion;
    public readonly ushort RawWidth;
    public readonly ushort RawHeight;
    public readonly ushort VendorId;
    public readonly ushort ProductId;
    public readonly byte MaxContacts;
    public readonly InputTransformFlags DefaultTransformFlags;
    private readonly ushort _reserved;

    public bool Equals(InputInfo other)
        => Capabilities == other.Capabilities
           && Kinds == other.Kinds
           && EventQueueCapacity == other.EventQueueCapacity
           && FirmwareVersion == other.FirmwareVersion
           && RawWidth == other.RawWidth
           && RawHeight == other.RawHeight
           && VendorId == other.VendorId
           && ProductId == other.ProductId
           && MaxContacts == other.MaxContacts
           && DefaultTransformFlags == other.DefaultTransformFlags;

    public override bool Equals(object? obj) => obj is InputInfo other && Equals(other);

    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(Capabilities);
        hash.Add(Kinds);
        hash.Add(EventQueueCapacity);
        hash.Add(FirmwareVersion);
        hash.Add(RawWidth);
        hash.Add(RawHeight);
        hash.Add(VendorId);
        hash.Add(ProductId);
        hash.Add(MaxContacts);
        hash.Add(DefaultTransformFlags);
        return hash.ToHashCode();
    }

    public static bool operator ==(InputInfo left, InputInfo right) => left.Equals(right);

    public static bool operator !=(InputInfo left, InputInfo right) => !left.Equals(right);

    public override string ToString()
        => $"InputInfo(Raw={RawWidth}x{RawHeight}, MaxContacts={MaxContacts}, Caps={Capabilities})";
}

/// <summary>
/// Dynamic 40-byte input telemetry snapshot mirroring C <c>os_input_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct InputState : IEquatable<InputState>
{
    public readonly ulong EventCount;
    public readonly ulong FrameCount;
    public readonly uint OverflowCount;
    public readonly uint ErrorCount;
    public readonly uint RecoveryCount;
    public readonly uint QueuedEvents;
    public readonly ushort LogicalWidth;
    public readonly ushort LogicalHeight;
    public readonly byte ActiveContacts;
    public readonly InputTransformFlags TransformFlags;
    private readonly byte _powerState;
    private readonly byte _faulted;

    public InputPowerState PowerState => (InputPowerState)_powerState;

    public bool Faulted => _faulted != 0;

    public bool Equals(InputState other)
        => EventCount == other.EventCount
           && FrameCount == other.FrameCount
           && OverflowCount == other.OverflowCount
           && ErrorCount == other.ErrorCount
           && RecoveryCount == other.RecoveryCount
           && QueuedEvents == other.QueuedEvents
           && LogicalWidth == other.LogicalWidth
           && LogicalHeight == other.LogicalHeight
           && ActiveContacts == other.ActiveContacts
           && TransformFlags == other.TransformFlags
           && _powerState == other._powerState
           && _faulted == other._faulted;

    public override bool Equals(object? obj) => obj is InputState other && Equals(other);

    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(EventCount);
        hash.Add(FrameCount);
        hash.Add(OverflowCount);
        hash.Add(ErrorCount);
        hash.Add(RecoveryCount);
        hash.Add(QueuedEvents);
        hash.Add(LogicalWidth);
        hash.Add(LogicalHeight);
        hash.Add(ActiveContacts);
        hash.Add(TransformFlags);
        hash.Add(_powerState);
        hash.Add(_faulted);
        return hash.ToHashCode();
    }

    public static bool operator ==(InputState left, InputState right) => left.Equals(right);

    public static bool operator !=(InputState left, InputState right) => !left.Equals(right);

    public override string ToString()
        => $"InputState(Events={EventCount}, Queued={QueuedEvents}, Contacts={ActiveContacts}, Power={PowerState})";
}

/// <summary>
/// Exclusive typed input device session wrapping C <c>os_input</c> (touch, keypad, relative).
/// </summary>
public sealed unsafe class InputDevice : TypedDeviceBase
{
    public const int MaxTouchPoints = 10;

    private InputDevice(uint handle)
        : base(handle)
    {
    }

    public static InputErrorDetail GetErrorDetail(OsResult result)
        => result.Domain == OsErrorDomain.Input
            ? (InputErrorDetail)result.Detail
            : InputErrorDetail.None;

    public static OsResult TryOpen(string path, out InputDevice? device)
        => DeviceOpenHelper.TryOpenPath(
            path,
            OsErrorDomain.Input,
            &NativeInput.OpenPath,
            &NativeInput.Close,
            static h => new InputDevice(h),
            out device);

    public static InputDevice Open(string path)
        => DeviceOpenHelper.OpenPath(
            path,
            OsErrorDomain.Input,
            &NativeInput.OpenPath,
            &NativeInput.Close,
            static h => new InputDevice(h));

    public static OsResult TryOpenAlias(string alias, out InputDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(
            alias,
            optional,
            OsErrorDomain.Input,
            &NativeInput.Open,
            &NativeInput.Close,
            static h => new InputDevice(h),
            out device);

    public static InputDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(
            alias,
            OsErrorDomain.Input,
            &NativeInput.Open,
            &NativeInput.Close,
            static h => new InputDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out InputDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(
            descriptor,
            OsFamilyKind.Input,
            OsErrorDomain.Input,
            &NativeInput.OpenDevice,
            &NativeInput.Close,
            static h => new InputDevice(h),
            out device);

    public static InputDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(
            descriptor,
            OsFamilyKind.Input,
            OsErrorDomain.Input,
            &NativeInput.OpenDevice,
            &NativeInput.Close,
            static h => new InputDevice(h));

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.Input, &NativeInput.Abort);

    public void Abort()
        => AbortNative(&NativeInput.Abort, "InputDevice.Abort");

    public OsResult TryRead(Span<InputEvent> destination, OsDeadline deadline, out int count)
    {
        count = 0;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Input);
        }

        if (destination.IsEmpty)
        {
            return OsResult.FromError(OsStatusCode.InvalidArgument, OsErrorDomain.Input);
        }

        uint outCount = 0;
        fixed (InputEvent* ptr = destination)
        {
            OsResult res = NativeInput.Read(handle, ptr, (uint)destination.Length, &outCount, deadline);
            if (res.IsOk)
            {
                count = checked((int)outCount);
            }

            return res;
        }
    }

    public OsResult TryRead(Span<InputEvent> destination, out int count)
        => TryRead(destination, OsDeadline.Infinite, out count);

    public int Read(Span<InputEvent> destination, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryRead(destination, deadline, out int count).ThrowIfFailed("InputDevice.Read");
        return count;
    }

    public int Read(Span<InputEvent> destination)
        => Read(destination, OsDeadline.Infinite);

    public OsResult TryGetTouchState(out InputTouchSnapshot snapshot)
        => TryQueryNative(OsErrorDomain.Input, &NativeInput.GetTouchState, out snapshot);

    public InputTouchSnapshot GetTouchState()
        => QueryNative<InputTouchSnapshot>(&NativeInput.GetTouchState, "InputDevice.GetTouchState");

    public OsResult TryFlush()
        => TryInvokeNative(OsErrorDomain.Input, &NativeInput.Flush);

    public void Flush()
        => InvokeNative(&NativeInput.Flush, "InputDevice.Flush");

    public OsResult TryGetInfo(out InputInfo info)
        => TryQueryNative(OsErrorDomain.Input, &NativeInput.GetInfo, out info);

    public InputInfo GetInfo()
        => QueryNative<InputInfo>(&NativeInput.GetInfo, "InputDevice.GetInfo");

    public OsResult TryGetState(out InputState state)
        => TryQueryNative(OsErrorDomain.Input, &NativeInput.GetState, out state);

    public InputState GetState()
        => QueryNative<InputState>(&NativeInput.GetState, "InputDevice.GetState");

    public OsResult TryGetTransform(out InputTransform transform)
        => TryQueryNative(OsErrorDomain.Input, &NativeInput.GetTransform, out transform);

    public InputTransform GetTransform()
        => QueryNative<InputTransform>(&NativeInput.GetTransform, "InputDevice.GetTransform");

    public OsResult TrySetTransform(InputTransform transform)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Input);
        }

        InputTransform local = transform;
        return NativeInput.SetTransform(handle, &local);
    }

    public void SetTransform(InputTransform transform)
    {
        _ = GetHandleOrThrow();
        TrySetTransform(transform).ThrowIfFailed("InputDevice.SetTransform");
    }

    public OsResult TrySetPower(InputPowerState state)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Input);
        }

        return NativeInput.SetPower(handle, (uint)state);
    }

    public void SetPower(InputPowerState state)
    {
        _ = GetHandleOrThrow();
        TrySetPower(state).ThrowIfFailed("InputDevice.SetPower");
    }

    public OsResult TryHardwareReset()
        => TryInvokeNative(OsErrorDomain.Input, &NativeInput.HwReset);

    public void HardwareReset()
        => InvokeNative(&NativeInput.HwReset, "InputDevice.HardwareReset");

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeInput.Close(handle, deadline);
}
