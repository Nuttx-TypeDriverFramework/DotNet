using System.Runtime.InteropServices;

namespace NuttX.Typed.Interop;

/// <summary>
/// Blittable 2-field alias descriptor matching C <c>os_&lt;fam&gt;_alias</c>
/// (<c>const char *name; bool optional;</c>) across 32-bit and 64-bit ABIs.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct NativeAlias
{
    public byte* Name;
    public byte Optional;
}
