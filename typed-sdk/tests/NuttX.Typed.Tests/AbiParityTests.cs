using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NuttX.Typed.Interop;

namespace NuttX.Typed.Tests;

internal static unsafe class AbiParityTests
{
    private readonly record struct ManagedStructSpec(
        string CName,
        Type ManagedType,
        int ManagedSize,
        string? Field1,
        string? Field2,
        string? Field3);

    private static ManagedStructSpec Spec<T>(string cName, string? f1 = null, string? f2 = null, string? f3 = null)
        where T : unmanaged
        => new(cName, typeof(T), Unsafe.SizeOf<T>(), f1, f2, f3);

    private static ManagedStructSpec[] BuildExpectedSpecs() =>
    [
        /* Core / Platform / ABI Bridge */
        Spec<OsResult>("os_result", "Code", "Domain", "Detail"),
        Spec<OsDeadline>("os_deadline", "MonotonicNs"),
        Spec<NativeMemoryWindow>("os_memory_window", "Name", "MasterMask", "CacheLineBytes"),
        Spec<NativeAliasEntry>("os_alias_entry", "Alias", "Optional", "Compatible"),
        Spec<NativeDeviceInfo>("os_dotnet_device_info", "Name", "Handle", "State"),

        /* DMA / Memory */
        Spec<NativeMemoryTopology>("os_memory_topology", "Windows", "CacheOps", "HeapCount"),
        Spec<NativeDmaHeapDesc>("os_dma_heap_desc", "Name", "MasterMask", "UseKrnHeap"),
        Spec<NativeDmaHeapInfo>("os_dma_heap_info", "WindowName", "MasterMask", "Preference"),

        /* Surface */
        Spec<OsRect>("os_rect", "X", "Width", "Height"),
        Spec<OsSurfaceSpec>("os_surface_spec", "Width", "Height", "Format"),
        Spec<NativeSurfaceDesc>("os_surface", "SizeBytes", "Format", "CpuBandCroppable"),

        /* Waitset */
        Spec<WaitsetEvent>("os_waitset_event", "UserKey", "SourceKindRaw", "Entry"),
        Spec<WaitsetState>("os_waitset_state", "BoundCount", "_wakePending", "_aborted"),

        /* Generic Family Aliases */
        Spec<NativeAlias>("os_gpio_alias", "Name", "Optional"),
        Spec<NativeAlias>("os_uart_alias", "Name", "Optional"),
        Spec<NativeAlias>("os_display_alias", "Name", "Optional"),
        Spec<NativeAlias>("os_timer_alias", "Name", "Optional"),

        /* 1. GPIO */
        Spec<GpioEvent>("os_gpio_event", "TimestampNs", "Edge", "Sequence"),
        Spec<GpioInfo>("os_gpio_info", "Direction", "DebounceMs", "_activeLow"),
        Spec<GpioState>("os_gpio_state", "EdgeCount"),

        /* 2. UART */
        Spec<UartLineConfig>("os_uart_line", "BaudRate", "DataBits", "StopHalfBits"),
        Spec<UartRxInfo>("os_uart_rx_info", "BytesRead", "Flags", "DroppedBytes"),
        Spec<UartInfo>("os_uart_info", "InitialLine", "RxRingBytes", "_rxEnabled"),
        Spec<UartState>("os_uart_state", "ActualLine", "RxBytes", "RxUnreadBytes"),

        /* 3. SPI */
        Spec<SpiSlaveConfig>("os_spi_slave_config", "CsId", "Mode", "_lsbFirst"),
        Spec<SpiTransferSegment>("os_spi_transfer_desc", "TxBuffer", "Length", "_keepCsActive"),
        Spec<SpiInfo>("os_spi_info", "BusMaxHz", "CsId", "_lsbFirst"),
        Spec<SpiState>("os_spi_state", "TxBytes", "ActualHz", "_busy"),

        /* 4. I2C */
        Spec<I2cSlaveConfig>("os_i2c_slave_config", "Address"),
        Spec<I2cMessage>("os_i2c_msg", "Direction", "TxBuffer", "Length"),
        Spec<I2cInfo>("os_i2c_info", "SpeedHz", "Address", "_autoRecover"),
        Spec<I2cState>("os_i2c_state", "TxCount", "TimeoutCount", "_busBusy"),

        /* 5. CAN */
        Spec<CanFrame>("os_can_frame", "TimestampNs", "Data", "_reserved0"),
        Spec<CanFilter>("os_can_filter", "IdType", "Action", "Id2"),
        Spec<CanGlobalFilter>("os_can_global_filter", "NonMatchingStd", "_rejectRemoteStd", "_rejectRemoteExt"),
        Spec<CanInfo>("os_can_info", "NominalBps", "MaxPayloadBytes", "_brsEnabled"),
        Spec<CanState>("os_can_state", "BusState", "RxFrames", "BusOffCount"),

        /* 6. PWM */
        Spec<PwmInfo>("os_pwm_info", "TimerClockHz", "Polarity", "_periodMutable"),
        Spec<PwmState>("os_pwm_state", "ActualPeriodNs", "ActualDutyPpm", "_running"),

        /* 7. ADC */
        Spec<AdcInfo>("os_adc_info", "ResolutionBits", "InternalKind", "VrefMicrovolts"),
        Spec<AdcState>("os_adc_state", "SampleCount", "ErrorCount", "_calibrated"),

        /* 8. ADC Stream */
        Spec<AdcStreamRxInfo>("os_adc_stream_rx_info", "FramesRead", "DroppedFrames", "Flags"),
        Spec<AdcStreamInfo>("os_adc_stream_info", "ResolutionBits", "FullScaleCode", "RingFrames"),
        Spec<AdcStreamState>("os_adc_stream_state", "TotalFrames", "QueuedFrames", "_calibrated"),

        /* 9. DAC */
        Spec<DacInfo>("os_dac_info", "Capabilities", "MaxStreamSamples", "_outputMode0"),
        Spec<DacState>("os_dac_state", "SingleWriteCount", "StreamState", "_streamDual"),

        /* 10. DISPLAY */
        Spec<NativeDisplayLayerCfg>("os_display_layer_cfg", "Surface", "Dst", "ColorKeyEnable"),
        Spec<DisplayInfo>("os_display_info", "Width", "DefaultFormat", "MaxLayers"),
        Spec<DisplayState>("os_display_state", "Power", "FrameCount", "PresentDrops"),

        /* 11. GFX2D */
        Spec<NativeGfx2dCmdFill>("os_gfx2d_cmd_fill", "ColorArgb8888"),
        Spec<NativeGfx2dCmdFillBlend>("os_gfx2d_cmd_fill_blend", "Bg", "ColorArgb8888", "BgY"),
        Spec<NativeGfx2dCmdBlit>("os_gfx2d_cmd_blit", "Src", "AlphaMode", "Alpha"),
        Spec<NativeGfx2dCmdBlend>("os_gfx2d_cmd_blend", "Fg", "BgX", "FgAlpha"),
        Spec<NativeGfx2dCmdBlendBg>("os_gfx2d_cmd_blend_bg", "Fg", "FgAlphaMode", "FgAlpha"),
        Spec<NativeGfx2dCmdMaskBlend>("os_gfx2d_cmd_mask_blend", "Mask", "ColorArgb8888", "BgY"),
        Spec<NativeGfx2dCmd>("os_gfx2d_cmd", "Op", "Dst", "Union"),
        Spec<Gfx2dInfo>("os_gfx2d_info", "Capabilities", "MaxWidth", "BatchChunkSize"),
        Spec<Gfx2dState>("os_gfx2d_state", "OpCount", "OpenSessions", "_faulted"),

        /* 12. JPEG */
        Spec<JpegImageInfo>("os_jpeg_image_info", "Chroma", "Width", "_hwDecodable"),
        Spec<JpegDecodeOptions>("os_jpeg_decode_opts", "DstX", "DstY", "_clipToDst"),
        Spec<JpegEncodeOptions>("os_jpeg_encode_opts", "Chroma", "SourceRect", "Quality"),
        Spec<JpegInfo>("os_jpeg_info", "Capabilities", "MaxWidth", "SourceAlignBytes"),
        Spec<JpegState>("os_jpeg_state", "DecodeCount", "OpenSessions", "_faulted"),

        /* 13. INPUT */
        Spec<InputEvent>("os_input_event", "TimestampUs", "Code", "Flags"),
        Spec<InputTouchPoint>("os_input_touch_point", "X", "SlotId", "_active"),
        Spec<InputTouchSnapshot>("os_input_touch_snapshot", "TimestampUs", "Count", "_points"),
        Spec<InputTransform>("os_input_transform", "_swapXY", "_invertX", "_invertY"),
        Spec<InputInfo>("os_input_info", "Capabilities", "RawWidth", "DefaultTransformFlags"),
        Spec<InputState>("os_input_state", "EventCount", "LogicalWidth", "_faulted"),

        /* 14. USB DEV */
        Spec<UsbSetupPacket>("os_usb_setup_packet", "RequestType", "Value", "Length"),
        Spec<UsbDeviceInfo>("os_usb_dev_info", "VendorId", "MaxSpeed", "_dmaEnabled"),
        Spec<UsbDeviceStateInfo>("os_usb_dev_state_info", "State", "EventSequence", "EpErrorCount"),

        /* 15. USB SERIAL */
        Spec<UsbSerialLineCoding>("os_usb_serial_line_coding", "BaudRate", "StopBits", "DataBits"),
        Spec<UsbSerialInfo>("os_usb_serial_info", "RxRingBytes", "InterfaceNumber", "_requireDtr"),
        Spec<UsbSerialState>("os_usb_serial_state", "_configured", "LineCoding", "TxBytes"),

        /* 16. USB BULK */
        Spec<UsbBulkInfo>("os_usb_bulk_info", "RxBufferBytes", "MaxPacketSize", "OutEndpoint"),
        Spec<UsbBulkState>("os_usb_bulk_state", "_configured", "RxBytes", "RxErrorCount"),

        /* 17. USB MSC */
        Spec<NativeUsbMscInfo>("os_usb_msc_info", "IoBufBytes", "Vendor", "Revision"),
        Spec<UsbMscState>("os_usb_msc_state", "_configured", "SectorCount", "ResetCount"),
        Spec<UsbMscServiceConfig>("os_usb_msc_service_config", "Priority", "StackBytes"),

        /* 18. USB NET */
        Spec<NativeUsbNetInfo>("os_usb_net_info", "IfName", "Mtu", "NtbOutMaxBytes"),
        Spec<UsbNetState>("os_usb_net_state", "_configured", "RxFrames", "LinkChanges"),

        /* 19. TIMER */
        Spec<TimerEvent>("os_timer_event", "MonotonicNs", "Events", "Sequence"),
        Spec<TimerEncoderSample>("os_timer_encoder_sample", "Position", "Direction", "OverflowIrqs"),
        Spec<TimerCaptureSample>("os_timer_capture_sample", "TimestampTicks", "DutyPpm", "OvercaptureCount"),
        Spec<TimerInfo>("os_timer_info", "Capabilities", "TickHz", "_periodMutable"),
        Spec<TimerState>("os_timer_state", "DesiredPeriodNs", "ActiveMode", "_listenerBound"),

        /* 20. RTC */
        Spec<RtcTime>("os_rtc_time", "Year", "Second", "SubsecondNs"),
        Spec<RtcAlarmConfig>("os_rtc_alarm_config", "Mode", "MatchMask", "Time"),
        Spec<RtcAlarmEvent>("os_rtc_alarm_event", "MonotonicNs", "Sequence", "AlarmId"),
        Spec<RtcInfo>("os_rtc_info", "Capabilities", "MinYear", "_syncWallClock"),
        Spec<RtcState>("os_rtc_state", "AlarmArmedMask", "_calendarValid", "OpenSessions"),

        /* 21. WDT */
        Spec<WdtConfig>("os_wdt_config", "TimeoutUs", "WindowMinUs", "PretimeoutUs"),
        Spec<WdtInfo>("os_wdt_info", "MinTimeoutUs", "Capabilities", "_debugFreezeEnabled"),
        Spec<WdtState>("os_wdt_state", "LastFeedUs", "PretimeoutCount", "_running"),

        /* 22. CRC */
        Spec<CrcConfig>("os_crc_config", "Poly", "WidthBits", "_reflectOut"),
        Spec<NativeCrcStream>("os_crc_stream", "Bytes", "Config", "Magic"),
        Spec<CrcInfo>("os_crc_info", "WidthMask", "DefaultPoly", "SliceBytes"),
        Spec<CrcState>("os_crc_state", "TotalBytes", "OpenSessions", "TimeoutCount"),

        /* 23. RNG */
        Spec<RngInfo>("os_rng_info", "Capabilities", "WordBytes", "SliceBytes"),
        Spec<RngState>("os_rng_state", "TotalBytes", "SeedErrorCount", "TimeoutCount"),

        /* 24. MTD */
        Spec<MtdInfo>("os_mtd_info", "TotalBytes", "JedecId", "Capabilities"),
        Spec<NativeMtdXipView>("os_mtd_xip_view", "Base", "SizeBytes", "Executable"),
        Spec<MtdState>("os_mtd_state", "ReadBytes", "ErrorCount", "_xipActive"),

        /* 25. BLOCK */
        Spec<NativeBlockInfo>("os_block_info", "SectorCount", "MediaKind", "ProductName"),
        Spec<BlockState>("os_block_state", "ReadSectors", "MediaGeneration", "_vfsMounted"),
        Spec<NativeBlockMediaState>("os_block_media_state", "Present", "VfsMounted", "VfsPath"),
        Spec<NativeBlockAutomountInfo>("os_block_automount_info", "DevPath", "Running", "LastMountErrno"),

        /* 26. ETH */
        Spec<NativeEthInfo>("os_eth_info", "IfName", "PhyId", "RxDescCount"),
        Spec<EthState>("os_eth_state", "_ifUp", "RxFrames", "LinkChanges"),
    ];

    public static void RunAll(TestRunner runner)
    {
        runner.Run("AbiParity", "AllStructsSizeAndOffsets", VerifyAllStructs);
        runner.Run("AbiParity", "RuntimeOpaqueSizeQueries", VerifyRuntimeSizeQueries);
        runner.Run("AbiParity", "Gfx2dUnionSize", VerifyGfx2dUnionAndMacAddress);
        runner.Run("AbiParity", "AllNativeEntryPointsResolve", VerifyAllNativeEntryPointsResolve);
    }

    private static void VerifyAllStructs()
    {
        ManagedStructSpec[] specs = BuildExpectedSpecs();
        var specByName = new Dictionary<string, ManagedStructSpec>(specs.Length, StringComparer.Ordinal);
        foreach (ManagedStructSpec s in specs)
        {
            specByName.Add(s.CName, s);
        }

        uint count = TestHostInterop.AbiCheckCount();
        Assert.Equal((uint)specs.Length, count, "C ABI table count vs C# spec count");

        var errors = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        for (uint i = 0; i < count; i++)
        {
            NativeAbiEntry entry = default;
            int rc = TestHostInterop.AbiCheckAt(i, &entry);
            Assert.Equal(0, rc, $"AbiCheckAt({i})");

            string cName = Marshal.PtrToStringUTF8(entry.Name) ?? $"<null:{i}>";
            seen.Add(cName);

            if (!specByName.TryGetValue(cName, out ManagedStructSpec spec))
            {
                errors.Add($"Unmapped C struct '{cName}' (size={entry.Size})");
                continue;
            }

            if ((uint)spec.ManagedSize != entry.Size)
            {
                errors.Add(
                    $"SIZE MISMATCH {cName} <-> {spec.ManagedType.Name}: C sizeof={entry.Size}, C# SizeOf={spec.ManagedSize}");
            }

            CheckFieldOffset(cName, spec.ManagedType, entry.Field1Name, entry.Field1Off, spec.Field1, errors);
            CheckFieldOffset(cName, spec.ManagedType, entry.Field2Name, entry.Field2Off, spec.Field2, errors);
            CheckFieldOffset(cName, spec.ManagedType, entry.Field3Name, entry.Field3Off, spec.Field3, errors);
        }

        foreach (ManagedStructSpec spec in specs)
        {
            if (!seen.Contains(spec.CName))
            {
                errors.Add($"C# spec '{spec.CName}' missing from C abi_layout_export.c");
            }
        }

        if (errors.Count > 0)
        {
            throw new AssertionFailedException(
                $"{errors.Count} ABI parity mismatch(es) across {count} structs:\n  " +
                string.Join("\n  ", errors));
        }

        Console.WriteLine($"    Verified 100% sizeof + field offset parity across {count} C/C# structs.");
    }

    private static void CheckFieldOffset(
        string cName,
        Type managedType,
        nint cFieldNamePtr,
        uint cOffset,
        string? managedFieldName,
        List<string> errors)
    {
        if (cFieldNamePtr == nint.Zero || managedFieldName is null)
        {
            return;
        }

        string cField = Marshal.PtrToStringUTF8(cFieldNamePtr) ?? "<null>";
        uint csOffset = checked((uint)Marshal.OffsetOf(managedType, managedFieldName).ToInt64());
        if (csOffset != cOffset)
        {
            errors.Add(
                $"OFFSET MISMATCH {cName}.{cField} <-> {managedType.Name}.{managedFieldName}: C offsetof={cOffset}, C# OffsetOf={csOffset}");
        }
    }

    private static void VerifyRuntimeSizeQueries()
    {
        uint surfSize = NativeSurface.GetSurfaceSize();
        Assert.Equal((uint)Unsafe.SizeOf<NativeSurfaceDesc>(), surfSize, "os_dotnet_surface_size vs NativeSurfaceDesc");

        uint wsBytes = 0;
        uint entryBytes = 0;
        NativeWaitset.GetSizes(&wsBytes, &entryBytes);
        Assert.True(wsBytes > 0, $"os_waitset size must be > 0, got {wsBytes}");
        Assert.True(entryBytes > 0, $"os_waitset_entry size must be > 0, got {entryBytes}");

        for (uint kind = 1; kind <= 18; kind++)
        {
            uint sz = NativeWaitset.GetAdapterSize(kind);
            Assert.True(sz >= entryBytes, $"Waitset adapter kind {kind} size ({sz}) must be >= entry size ({entryBytes})");
        }

        Assert.Equal(0u, NativeWaitset.GetAdapterSize(0u), "Unknown adapter kind 0 must return 0");
        Assert.Equal(0u, NativeWaitset.GetAdapterSize(999u), "Unknown adapter kind 999 must return 0");
    }

    private static void VerifyGfx2dUnionAndMacAddress()
    {
        Assert.Equal(6, Unsafe.SizeOf<MacAddress>(), "MacAddress must be 6 bytes");
        int unionSz = Unsafe.SizeOf<NativeGfx2dCmdUnion>();
        int maxVariant = Math.Max(
            Unsafe.SizeOf<NativeGfx2dCmdBlend>(),
            Unsafe.SizeOf<NativeGfx2dCmdMaskBlend>());
        Assert.Equal(maxVariant, unionSz, "NativeGfx2dCmdUnion size must equal largest variant");
    }

    private static void VerifyAllNativeEntryPointsResolve()
    {
        nint libHandle = TestHostInterop.NativeLibraryHandle;
        Assert.True(libHandle != nint.Zero, "Native host DLL must be loaded");

        const BindingFlags AllFlags =
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        var checkedSymbols = new HashSet<string>(StringComparer.Ordinal);
        var missing = new List<string>();

        foreach (Type t in typeof(OsResult).Assembly.GetTypes())
        {
            foreach (MethodInfo m in t.GetMethods(AllFlags))
            {
                DllImportAttribute? attr = m.GetCustomAttribute<DllImportAttribute>();
                if (attr is null || !string.Equals(attr.Value, NativeLib.Name, StringComparison.Ordinal))
                {
                    continue;
                }

                string entryPoint = string.IsNullOrEmpty(attr.EntryPoint) ? m.Name : attr.EntryPoint;
                if (!checkedSymbols.Add(entryPoint))
                {
                    continue;
                }

                if (!NativeLibrary.TryGetExport(libHandle, entryPoint, out _))
                {
                    missing.Add($"{t.FullName}.{m.Name} -> {entryPoint}");
                }
            }
        }

        Assert.True(checkedSymbols.Count >= 200, $"Expected >= 200 P/Invoke symbols, found {checkedSymbols.Count}");
        if (missing.Count > 0)
        {
            throw new AssertionFailedException(
                $"{missing.Count} missing native symbol(s) in typed_dotnet_host.dll:\n  " +
                string.Join("\n  ", missing));
        }

        Console.WriteLine($"    Verified 100% export resolution across {checkedSymbols.Count} P/Invoke entry points.");
    }
}
