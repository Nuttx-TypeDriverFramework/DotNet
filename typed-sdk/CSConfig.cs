using CSConfig.Runtime;

namespace DotNet.TypedSdk.ConfigDescriptions;

internal sealed class DotNetTypedSdkMenu : Menu
{
    public Config<bool> DotNetTypedSdk { get; private set; } = null!;

    internal DotNetTypedSdkMenu()
    {
        if (Symbols.TypedDriverFramework.Value)
        {
            DotNetTypedSdk = this.Config<bool>("DOTNET_TYPED_SDK")
                .Prompt("C# NativeAOT Typed Driver SDK native ABI bridge")
                .Default(false)
                .Help("Exports stateless C ABI helpers for opaque DeviceTree metadata and waitset adapters used by NuttX.Typed C# applications.");
        }
    }
}
