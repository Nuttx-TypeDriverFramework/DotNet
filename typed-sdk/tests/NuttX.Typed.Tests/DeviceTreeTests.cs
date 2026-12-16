namespace NuttX.Typed.Tests;

internal static class DeviceTreeTests
{
    public static void RunAll(TestRunner runner)
    {
        runner.Run("DeviceTree", "BoardMetadataAndFingerprint", TestBoardMetadataAndFingerprint);
        runner.Run("DeviceTree", "EnumerateDevicesAliasesAndConsole", TestEnumerateDevicesAliasesAndConsole);
        runner.Run("DeviceTree", "ResolvePathAndAlias", TestResolvePathAndAlias);
        runner.Run("DeviceTree", "DefaultDtbValidation", TestDefaultDtbValidation);
        runner.Run("DeviceTree", "ApplyValidOverlayAndOpenNewDevice", TestApplyValidOverlayAndOpenNewDevice);
        runner.Run("DeviceTree", "RejectBadOverlayWithDiagnostic", TestRejectBadOverlayWithDiagnostic);
        runner.Run("DeviceTree", "ApplyOverlayEmptyDoesNotLeakStaleError", TestApplyOverlayEmptyDoesNotLeakStaleError);
    }

    private static void TestBoardMetadataAndFingerprint()
    {
        TestHostInterop.ResetFixture();

        Assert.Equal("host-dotnet-sim", DeviceTree.BoardName, "BoardName");
        Assert.Equal(480_000_000UL, DeviceTree.SystemClockHz, "SystemClockHz");
        Assert.Equal(9, DeviceTree.DeviceCount, "Initial DeviceCount");
        Assert.Equal(9, DeviceTree.AliasCount, "Initial AliasCount");

        byte[] fp = DeviceTree.GetExpectedFingerprint();
        Assert.Equal(DeviceTree.FingerprintLength, fp.Length, "Fingerprint length");
        Assert.Equal((byte)0xA1, fp[0], "Fingerprint[0]");
        Assert.Equal((byte)0x01, fp[31], "Fingerprint[31]");

        Span<byte> spanFp = stackalloc byte[DeviceTree.FingerprintLength];
        Assert.True(DeviceTree.TryGetExpectedFingerprint(spanFp), "TryGetExpectedFingerprint");
        Assert.True(spanFp.SequenceEqual(fp), "Span fingerprint matches array");
    }

    private static void TestEnumerateDevicesAliasesAndConsole()
    {
        TestHostInterop.ResetFixture();

        DeviceDescriptor? console = DeviceTree.GetChosenConsole();
        Assert.True(console.HasValue, "Chosen console must exist");
        Assert.Equal("uart0", console!.Value.Name, "Chosen console name");
        Assert.Equal(OsFamilyKind.Uart, console.Value.Family, "Chosen console family");
        Assert.Equal(DeviceState.Ready, console.Value.State, "Chosen console state");

        DeviceDescriptor[] devices = DeviceTree.GetDevices();
        Assert.Equal(9, devices.Length, "GetDevices length");
        Assert.True(devices.Any(d => d.Name == "gpio0" && d.Family == OsFamilyKind.Gpio && d.State == DeviceState.Ready), "gpio0 present");
        Assert.True(devices.Any(d => d.Name == "display0" && d.Family == OsFamilyKind.Display && d.State == DeviceState.Ready), "display0 present");
        Assert.True(devices.Any(d => d.Name == "gfx2d0" && d.Family == OsFamilyKind.Gfx2d && d.State == DeviceState.Ready), "gfx2d0 present");

        DeviceDescriptor? found = DeviceTree.FindDevice("rtc0");
        Assert.True(found.HasValue, "FindDevice(rtc0)");
        Assert.Equal(OsFamilyKind.Rtc, found!.Value.Family, "rtc0 family");
        Assert.False(DeviceTree.FindDevice("nonexistent_dev").HasValue, "nonexistent_dev must be null");

        DeviceAliasInfo[] aliases = DeviceTree.GetAliases();
        Assert.Equal(9, aliases.Length, "GetAliases length");
        Assert.True(aliases.Any(a => a.Alias == "led0" && a.TargetName == "gpio0" && a.Family == OsFamilyKind.Gpio), "led0 alias");
        Assert.True(aliases.Any(a => a.Alias == "console" && a.TargetName == "uart0" && a.Family == OsFamilyKind.Uart), "console alias");
    }

    private static void TestResolvePathAndAlias()
    {
        TestHostInterop.ResetFixture();

        DeviceDescriptor uart = DeviceTree.ResolvePath("/dev/typed/uart0", OsFamilyKind.Uart);
        Assert.Equal("uart0", uart.Name, "ResolvePath uart0");

        DeviceDescriptor led = DeviceTree.ResolveAlias("led0", OsFamilyKind.Gpio);
        Assert.Equal("gpio0", led.Name, "ResolveAlias led0");

        OsResult mismatch = DeviceTree.TryResolvePath("/dev/typed/uart0", OsFamilyKind.Gpio, out _);
        Assert.Equal(OsStatusCode.TypeMismatch, mismatch.Code, "Family mismatch must return TypeMismatch");

        OsResult missingPath = DeviceTree.TryResolvePath("/dev/typed/no_such_dev", OsFamilyKind.Gpio, out _);
        Assert.Equal(OsStatusCode.NotFound, missingPath.Code, "Missing path must return NotFound");

        OsResult undeclaredAlias = DeviceTree.TryResolveAlias("no_such_alias", OsFamilyKind.Gpio, out _);
        Assert.Equal(OsStatusCode.InvalidArgument, undeclaredAlias.Code, "Undeclared alias must return InvalidArgument");

        OsResult optionalMissingAlias = DeviceTree.TryResolveAlias("no_such_alias", OsFamilyKind.Gpio, out DeviceDescriptor optDesc, optional: true);
        Assert.Equal(OsStatusCode.NotFound, optionalMissingAlias.Code, "Missing optional alias must return NotFound");
        Assert.False(optDesc.IsValid, "Missing optional alias must output invalid descriptor");
    }

    private static void TestDefaultDtbValidation()
    {
        TestHostInterop.ResetFixture();

        ReadOnlySpan<byte> dtb = DeviceTree.GetDefaultDtbBytes();
        Assert.True(dtb.Length >= 64, $"Default DTB too small: {dtb.Length}");
        Assert.True(DeviceTree.IsValid(dtb), "Default DTB must pass IsValid");
        Assert.True(DeviceTree.TryCheck(dtb, out BootFlags flags), "Default DTB must pass TryCheck");
        Assert.Equal(BootFlags.None, flags, "Valid default DTB should have BootFlags.None");

        byte[] corrupted = dtb.ToArray();
        corrupted[^4] ^= 0xFF;
        Assert.False(DeviceTree.IsValid(corrupted), "Corrupted DTB must fail IsValid");
        Assert.False(DeviceTree.TryCheck(corrupted, out _), "Corrupted DTB must fail TryCheck");
    }

    private static void TestApplyValidOverlayAndOpenNewDevice()
    {
        TestHostInterop.ResetFixture();

        Assert.False(DeviceTree.FindDevice("gpio_ext0").HasValue, "gpio_ext0 must not exist before overlay");
        ReadOnlySpan<byte> overlay = TestHostInterop.GetValidOverlayDtb();
        Assert.True(overlay.Length > 0, "Valid overlay DTB must be non-empty");

        DeviceTree.ApplyOverlay(overlay);

        Assert.Equal(10, DeviceTree.DeviceCount, "DeviceCount after overlay");
        DeviceDescriptor? ext = DeviceTree.FindDevice("gpio_ext0");
        Assert.True(ext.HasValue, "gpio_ext0 must exist after overlay");
        Assert.Equal(OsFamilyKind.Gpio, ext!.Value.Family, "gpio_ext0 family");
        Assert.Equal(DeviceState.Ready, ext.Value.State, "gpio_ext0 state");

        using GpioDevice gpio = GpioDevice.Open("gpio_ext0");
        Assert.Equal(GpioLevel.Active, gpio.Read(), "gpio_ext0 initial level is Active");
        gpio.Write(GpioLevel.Inactive);
        Assert.Equal(GpioLevel.Inactive, gpio.Read(), "gpio_ext0 after Write(Inactive)");

        // Apply-once contract: re-applying overlay must fail with AlreadyExists.
        OsResult second = DeviceTree.TryApplyOverlay(overlay);
        Assert.Equal(OsStatusCode.AlreadyExists, second.Code, "Second overlay must fail with AlreadyExists");
    }

    private static void TestRejectBadOverlayWithDiagnostic()
    {
        TestHostInterop.ResetFixture();

        ReadOnlySpan<byte> bad = TestHostInterop.GetBadOverlayDtb();
        Assert.True(bad.Length > 0, "Bad overlay DTB must be non-empty");

        OsResult res = DeviceTree.TryApplyOverlay(bad);
        Assert.True(res.IsFailed, "Bad overlay must fail");

        string diag = DeviceTree.GetLastOverlayError();
        Assert.False(string.IsNullOrWhiteSpace(diag), "GetLastOverlayError must report diagnostic text");

        byte[] badCopy = bad.ToArray();
        OsException ex = Assert.Throws<OsException>(() => DeviceTree.ApplyOverlay(badCopy), "ApplyOverlay(bad) must throw");
        Assert.True(ex.Result.IsFailed, "OsException carries failed result");
        Assert.Equal(9, DeviceTree.DeviceCount, "Failed overlay must leave device count unchanged");
    }

    private static void TestApplyOverlayEmptyDoesNotLeakStaleError()
    {
        TestHostInterop.ResetFixture();

        // Populate C last_overlay_error buffer via a bad DTB overlay first.
        ReadOnlySpan<byte> bad = TestHostInterop.GetBadOverlayDtb();
        Assert.True(bad.Length > 0, "Bad overlay DTB must be non-empty");
        OsResult badRes = DeviceTree.TryApplyOverlay(bad);
        Assert.True(badRes.IsFailed, "Bad overlay must fail");

        string staleDiag = DeviceTree.GetLastOverlayError();
        Assert.False(string.IsNullOrWhiteSpace(staleDiag), "GetLastOverlayError must contain stale diagnostic");

        // Empty span must throw InvalidArgument WITHOUT leaking stale C overlay diagnostic text.
        OsException ex = Assert.Throws<OsException>(
            () => DeviceTree.ApplyOverlay(ReadOnlySpan<byte>.Empty),
            "ApplyOverlay(Empty) must throw OsException");
        Assert.Equal(OsStatusCode.InvalidArgument, ex.Result.Code, "Empty overlay must fail with InvalidArgument");
        Assert.False(
            ex.Message.Contains(staleDiag, StringComparison.Ordinal),
            $"Empty ApplyOverlay must not leak stale error '{staleDiag}', got: {ex.Message}");
    }
}
