using System.Runtime.CompilerServices;
using CSConfig.Hardware;
using CSConfig.NuttX;

namespace DotNet.TypedSdk;

/// <summary>
/// .NET NativeAOT Typed Driver SDK service module node for unified resource-tree instantiation:
/// <c>new DotNetTypedSdk(kernel)</c>.
/// </summary>
[CSConfigModule("DotNet.typed-sdk")]
public sealed record DotNetTypedSdk : IServiceModuleNode
{
    public DotNetTypedSdk(
        NuttXKernel kernel,
        [CallerFilePath] string callerFile = "",
        [CallerMemberName] string callerMember = "")
    {
        ArgumentNullException.ThrowIfNull(kernel);
        Kernel = kernel;
        Source = string.IsNullOrWhiteSpace(callerFile)
            ? null
            : new SourceRef(callerFile, string.IsNullOrWhiteSpace(callerMember) ? nameof(DotNetTypedSdk) : callerMember);
    }

    public NuttXKernel Kernel { get; }
    IKernelModuleNode IServiceModuleNode.Kernel => Kernel;
    public string ModuleId => "DotNet.typed-sdk";
    public SourceRef? Source { get; }
}
