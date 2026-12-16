namespace NuttX.Typed.Tests;

internal static class Program
{
    private static int Main(string[] args)
    {
        string? explicitDll = null;
        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--host-dll", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                explicitDll = args[++i];
            }
        }

        Console.WriteLine("NuttX.Typed Host Integration & ABI Parity Test Suite");
        Console.WriteLine($"Runtime: {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription} ({System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture})");

        try
        {
            TestHostInterop.InitializeResolver(explicitDll);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"FATAL: {ex.Message}");
            return 2;
        }

        var runner = new TestRunner();
        AbiParityTests.RunAll(runner);
        DeviceTreeTests.RunAll(runner);
        MemoryManagerTests.RunAll(runner);
        WaitsetTests.RunAll(runner);
        PeripheralTests.RunAll(runner);

        runner.PrintSummary();
        return runner.Failed == 0 ? 0 : 1;
    }
}
