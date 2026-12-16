namespace NuttX.Typed;

public enum DeviceState : uint
{
    Unprobed = 0,
    Ready = 1,
    Failed = 2
}

[Flags]
public enum BootFlags : uint
{
    None = 0,
    FallbackDtb = 1u << 0,
    FingerprintMismatch = 1u << 1,
    OverlayApplied = 1u << 2
}

/// <summary>
/// Immutable snapshot of a Device Tree <c>os_device_desc</c> node.
/// </summary>
public readonly record struct DeviceDescriptor
{
    public string Name { get; }

    public OsFamilyKind Family { get; }

    public DeviceState State { get; }

    internal nint NativeHandle { get; }

    public bool IsValid => NativeHandle != 0;

    internal DeviceDescriptor(string name, OsFamilyKind family, DeviceState state, nint nativeHandle)
    {
        Name = name;
        Family = family;
        State = state;
        NativeHandle = nativeHandle;
    }
}

/// <summary>
/// Immutable snapshot of a Device Tree alias entry (<c>os_alias_entry</c>).
/// </summary>
public readonly record struct DeviceAliasInfo(
    string Alias,
    string? TargetName,
    OsFamilyKind Family,
    bool Optional = false,
    string? Compatible = null);
