using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed;

public enum GpioLevel : uint
{
    Inactive = 0u,
    Active = 1u
}

public enum GpioDirection : uint
{
    Input = 0u,
    Output = 1u
}

public enum GpioDrive : uint
{
    PushPull = 0u,
    OpenDrain = 1u
}

public enum GpioPull : uint
{
    None = 0u,
    Up = 1u,
    Down = 2u
}

/// <summary>
/// Logical GPIO edge flags mirroring C <c>os_gpio_edge</c>.
/// </summary>
[Flags]
public enum GpioEdge : uint
{
    None = 0u,
    Activate = 1u << 0,
    Deactivate = 1u << 1,
    Both = Activate | Deactivate
}

/// <summary>
/// Waitset subscription event mask for <see cref="GpioDevice"/>, bit-identical to <see cref="GpioEdge"/>
/// (in C <c>nuttx/typed/gpio.h</c>, <c>os_gpio_edge</c> doubles as the waitset event mask with <c>OS_GPIO_EV_ALL</c>).
/// </summary>
[Flags]
public enum GpioEventMask : uint
{
    None = GpioEdge.None,
    Activate = GpioEdge.Activate,
    Deactivate = GpioEdge.Deactivate,
    Both = GpioEdge.Both,
    All = GpioEdge.Both
}

[Flags]
public enum GpioCapabilities : uint
{
    None = 0u,
    Input = 1u << 0,
    Output = 1u << 1,
    Irq = 1u << 2
}

/// <summary>
/// Blittable 24-byte edge event record mirroring C <c>os_gpio_event</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct GpioEvent : IEquatable<GpioEvent>
{
    public readonly ulong TimestampNs;
    public readonly GpioEdge Edge;
    public readonly GpioLevel Level;
    public readonly uint Sequence;

    public bool Equals(GpioEvent other)
        => TimestampNs == other.TimestampNs
           && Edge == other.Edge
           && Level == other.Level
           && Sequence == other.Sequence;

    public override bool Equals(object? obj) => obj is GpioEvent other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(TimestampNs, Edge, Level, Sequence);

    public static bool operator ==(GpioEvent left, GpioEvent right) => left.Equals(right);

    public static bool operator !=(GpioEvent left, GpioEvent right) => !left.Equals(right);

    public override string ToString()
        => $"GpioEvent(Edge={Edge}, Level={Level}, Seq={Sequence}, Ts={TimestampNs}ns)";
}

/// <summary>
/// Blittable 24-byte static GPIO configuration snapshot mirroring C <c>os_gpio_info</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct GpioInfo : IEquatable<GpioInfo>
{
    public readonly GpioDirection Direction;
    public readonly GpioDrive Drive;
    public readonly GpioPull Pull;
    public readonly GpioCapabilities Capabilities;
    public readonly uint DebounceMs;
    private readonly byte _activeLow;

    public bool ActiveLow => _activeLow != 0;

    public bool Equals(GpioInfo other)
        => Direction == other.Direction
           && Drive == other.Drive
           && Pull == other.Pull
           && Capabilities == other.Capabilities
           && DebounceMs == other.DebounceMs
           && _activeLow == other._activeLow;

    public override bool Equals(object? obj) => obj is GpioInfo other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(Direction, Drive, Pull, Capabilities, DebounceMs, _activeLow);

    public static bool operator ==(GpioInfo left, GpioInfo right) => left.Equals(right);

    public static bool operator !=(GpioInfo left, GpioInfo right) => !left.Equals(right);

    public override string ToString()
        => $"GpioInfo(Dir={Direction}, Drive={Drive}, Pull={Pull}, Caps={Capabilities}, ActiveLow={ActiveLow})";
}

/// <summary>
/// Blittable 4-byte dynamic GPIO statistics snapshot mirroring C <c>os_gpio_state</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct GpioState : IEquatable<GpioState>
{
    public readonly uint EdgeCount;

    public bool Equals(GpioState other) => EdgeCount == other.EdgeCount;

    public override bool Equals(object? obj) => obj is GpioState other && Equals(other);

    public override int GetHashCode() => EdgeCount.GetHashCode();

    public static bool operator ==(GpioState left, GpioState right) => left.Equals(right);

    public static bool operator !=(GpioState left, GpioState right) => !left.Equals(right);

    public override string ToString() => $"GpioState(EdgeCount={EdgeCount})";
}

/// <summary>
/// Managed wrapper for a NuttX Typed GPIO session (<c>os_gpio</c>).
/// Subscribe to edge interrupts via <see cref="OsWaitset.Bind(GpioDevice, GpioEventMask, ulong, WaitsetFlags)"/>.
/// </summary>
public sealed unsafe class GpioDevice : TypedDeviceBase
{
    private GpioDevice(uint handle)
        : base(handle)
    {
    }

    public static OsResult TryOpen(string path, out GpioDevice? device)
        => DeviceOpenHelper.TryOpenPath(path, OsErrorDomain.Gpio, &NativeGpio.OpenPath, &NativeGpio.Close, static h => new GpioDevice(h), out device);

    public static GpioDevice Open(string path)
        => DeviceOpenHelper.OpenPath(path, OsErrorDomain.Gpio, &NativeGpio.OpenPath, &NativeGpio.Close, static h => new GpioDevice(h));

    public static OsResult TryOpenAlias(string alias, out GpioDevice? device, bool optional = false)
        => DeviceOpenHelper.TryOpenAlias(alias, optional, OsErrorDomain.Gpio, &NativeGpio.Open, &NativeGpio.Close, static h => new GpioDevice(h), out device);

    public static GpioDevice OpenAlias(string alias)
        => DeviceOpenHelper.OpenAlias(alias, OsErrorDomain.Gpio, &NativeGpio.Open, &NativeGpio.Close, static h => new GpioDevice(h));

    public static OsResult TryOpen(DeviceDescriptor descriptor, out GpioDevice? device)
        => DeviceOpenHelper.TryOpenDescriptor(descriptor, OsFamilyKind.Gpio, OsErrorDomain.Gpio, &NativeGpio.OpenDevice, &NativeGpio.Close, static h => new GpioDevice(h), out device);

    public static GpioDevice Open(DeviceDescriptor descriptor)
        => DeviceOpenHelper.OpenDescriptor(descriptor, OsFamilyKind.Gpio, OsErrorDomain.Gpio, &NativeGpio.OpenDevice, &NativeGpio.Close, static h => new GpioDevice(h));

    public OsResult TryRead(out GpioLevel level)
        => TryQueryNative(OsErrorDomain.Gpio, &NativeGpio.Read, out level);

    public GpioLevel Read()
        => QueryNative<GpioLevel>(&NativeGpio.Read, "GpioDevice.Read");

    public OsResult TryWrite(GpioLevel level)
    {
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Gpio);
        }

        return NativeGpio.Write(handle, level);
    }

    public void Write(GpioLevel level)
    {
        _ = GetHandleOrThrow();
        TryWrite(level).ThrowIfFailed("GpioDevice.Write");
    }

    public OsResult TryToggle()
        => TryInvokeNative(OsErrorDomain.Gpio, &NativeGpio.Toggle);

    public void Toggle()
        => InvokeNative(&NativeGpio.Toggle, "GpioDevice.Toggle");

    public OsResult TryWaitEdge(GpioEdge edgeMask, OsDeadline deadline, out GpioEvent gpioEvent)
    {
        gpioEvent = default;
        if (!TryGetHandle(out uint handle))
        {
            return DeviceOpenHelper.DisposedResult(OsErrorDomain.Gpio);
        }

        GpioEvent raw = default;
        OsResult res = NativeGpio.WaitEdge(handle, (uint)edgeMask, &raw, deadline);
        if (res.IsOk)
        {
            gpioEvent = raw;
        }

        return res;
    }

    public OsResult TryWaitEdge(GpioEdge edgeMask, out GpioEvent gpioEvent)
        => TryWaitEdge(edgeMask, OsDeadline.Infinite, out gpioEvent);

    public GpioEvent WaitEdge(GpioEdge edgeMask, OsDeadline deadline)
    {
        _ = GetHandleOrThrow();
        TryWaitEdge(edgeMask, deadline, out GpioEvent gpioEvent).ThrowIfFailed("GpioDevice.WaitEdge");
        return gpioEvent;
    }

    public GpioEvent WaitEdge(GpioEdge edgeMask)
        => WaitEdge(edgeMask, OsDeadline.Infinite);

    public OsResult TryAbort()
        => TryAbortNative(OsErrorDomain.Gpio, &NativeGpio.Abort);

    public void Abort()
        => AbortNative(&NativeGpio.Abort, "GpioDevice.Abort");

    public OsResult TryGetInfo(out GpioInfo info)
        => TryQueryNative(OsErrorDomain.Gpio, &NativeGpio.GetInfo, out info);

    public GpioInfo GetInfo()
        => QueryNative<GpioInfo>(&NativeGpio.GetInfo, "GpioDevice.GetInfo");

    public OsResult TryGetState(out GpioState state)
        => TryQueryNative(OsErrorDomain.Gpio, &NativeGpio.GetState, out state);

    public GpioState GetState()
        => QueryNative<GpioState>(&NativeGpio.GetState, "GpioDevice.GetState");

    protected override OsResult CloseNative(uint handle, OsDeadline deadline)
        => NativeGpio.Close(handle, deadline);
}
