using System.Runtime.InteropServices;

namespace NuttX.Typed.Interop;

internal static unsafe partial class NativeGpio
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_gpio_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_gpio_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_gpio_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_gpio_close")]
    internal static partial OsResult Close(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_gpio_read")]
    internal static partial OsResult Read(uint handle, GpioLevel* outLevel);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_gpio_write")]
    internal static partial OsResult Write(uint handle, GpioLevel level);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_gpio_toggle")]
    internal static partial OsResult Toggle(uint handle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_gpio_get_info")]
    internal static partial OsResult GetInfo(uint handle, GpioInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_gpio_get_state")]
    internal static partial OsResult GetState(uint handle, GpioState* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_gpio_wait_edge")]
    internal static partial OsResult WaitEdge(
        uint handle,
        uint edgeMask,
        GpioEvent* outEvent,
        OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_gpio_abort")]
    internal static partial OsResult Abort(uint handle);
}

internal static unsafe partial class NativeUart
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_uart_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_uart_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_uart_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_uart_close")]
    internal static partial OsResult Close(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_uart_configure")]
    internal static partial OsResult Configure(uint handle, UartLineConfig* line);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_uart_send")]
    internal static partial OsResult Send(
        uint handle,
        byte* buf,
        uint len,
        OsDeadline deadline,
        uint* sent);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_uart_drain")]
    internal static partial OsResult Drain(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_uart_read")]
    internal static partial OsResult Read(
        uint handle,
        byte* buf,
        uint cap,
        OsDeadline deadline,
        UartRxInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_uart_abort")]
    internal static partial OsResult Abort(uint handle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_uart_get_info")]
    internal static partial OsResult GetInfo(uint handle, UartInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_uart_get_state")]
    internal static partial OsResult GetState(uint handle, UartState* outState);
}

internal static unsafe partial class NativeSpi
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_spi_open")]
    internal static partial OsResult Open(
        NativeAlias* alias,
        SpiSlaveConfig* slave,
        uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_spi_open_path")]
    internal static partial OsResult OpenPath(
        byte* path,
        SpiSlaveConfig* slave,
        uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_spi_open_device")]
    internal static partial OsResult OpenDevice(
        nint busDev,
        SpiSlaveConfig* slave,
        uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_spi_close")]
    internal static partial OsResult Close(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_spi_get_info")]
    internal static partial OsResult GetInfo(uint handle, SpiInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_spi_get_state")]
    internal static partial OsResult GetState(uint handle, SpiState* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_spi_transfer")]
    internal static partial OsResult Transfer(
        uint handle,
        byte* txBuf,
        byte* rxBuf,
        uint len,
        OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_spi_transfer_seq")]
    internal static partial OsResult TransferSeq(
        uint handle,
        SpiTransferSegment* segs,
        uint segCount,
        OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_spi_send")]
    internal static partial OsResult Send(
        uint handle,
        byte* txBuf,
        uint len,
        OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_spi_recv")]
    internal static partial OsResult Recv(
        uint handle,
        byte* rxBuf,
        uint len,
        OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_spi_abort")]
    internal static partial OsResult Abort(uint handle);
}

internal static unsafe partial class NativeI2c
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_i2c_open")]
    internal static partial OsResult Open(
        NativeAlias* alias,
        I2cSlaveConfig* slave,
        uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_i2c_open_path")]
    internal static partial OsResult OpenPath(
        byte* path,
        I2cSlaveConfig* slave,
        uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_i2c_open_device")]
    internal static partial OsResult OpenDevice(
        nint busDev,
        I2cSlaveConfig* slave,
        uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_i2c_close")]
    internal static partial OsResult Close(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_i2c_probe")]
    internal static partial OsResult Probe(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_i2c_write")]
    internal static partial OsResult Write(
        uint handle,
        byte* txBuf,
        uint len,
        OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_i2c_read")]
    internal static partial OsResult Read(
        uint handle,
        byte* rxBuf,
        uint len,
        OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_i2c_write_read")]
    internal static partial OsResult WriteRead(
        uint handle,
        byte* txBuf,
        uint txLen,
        byte* rxBuf,
        uint rxLen,
        OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_i2c_transfer")]
    internal static partial OsResult Transfer(
        uint handle,
        I2cMessage* msgs,
        uint msgCount,
        OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_i2c_recover_bus")]
    internal static partial OsResult RecoverBus(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_i2c_abort")]
    internal static partial OsResult Abort(uint handle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_i2c_get_info")]
    internal static partial OsResult GetInfo(uint handle, I2cInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_i2c_get_state")]
    internal static partial OsResult GetState(uint handle, I2cState* outState);
}

internal static unsafe partial class NativeCan
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_can_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_can_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_can_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_can_close")]
    internal static partial OsResult Close(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_can_send")]
    internal static partial OsResult Send(uint handle, CanFrame* frame, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_can_drain")]
    internal static partial OsResult Drain(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_can_read")]
    internal static partial OsResult Read(uint handle, CanFrame* outFrame, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_can_read_batch")]
    internal static partial OsResult ReadBatch(
        uint handle,
        CanFrame* outFrames,
        uint maxFrames,
        OsDeadline deadline,
        uint* outCount);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_can_abort")]
    internal static partial OsResult Abort(uint handle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_can_set_filters")]
    internal static partial OsResult SetFilters(
        uint handle,
        CanFilter* filters,
        uint count,
        CanGlobalFilter* globalPolicy);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_can_set_mode")]
    internal static partial OsResult SetMode(uint handle, CanMode mode);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_can_recover_bus_off")]
    internal static partial OsResult RecoverBusOff(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_can_get_info")]
    internal static partial OsResult GetInfo(uint handle, CanInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_can_get_state")]
    internal static partial OsResult GetState(uint handle, CanState* outState);
}

internal static unsafe partial class NativePwm
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_pwm_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_pwm_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_pwm_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_pwm_close")]
    internal static partial OsResult Close(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_pwm_start")]
    internal static partial OsResult Start(uint handle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_pwm_stop")]
    internal static partial OsResult Stop(uint handle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_pwm_set_duty_ppm")]
    internal static partial OsResult SetDutyPpm(uint handle, uint dutyPpm);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_pwm_set_pulse_ns")]
    internal static partial OsResult SetPulseNs(uint handle, ulong pulseNs);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_pwm_set_period_duty")]
    internal static partial OsResult SetPeriodDuty(uint handle, ulong periodNs, uint dutyPpm);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_pwm_set_period_pulse")]
    internal static partial OsResult SetPeriodPulse(uint handle, ulong periodNs, ulong pulseNs);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_pwm_get_info")]
    internal static partial OsResult GetInfo(uint handle, PwmInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_pwm_get_state")]
    internal static partial OsResult GetState(uint handle, PwmState* outState);
}

internal static unsafe partial class NativeAdc
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_close")]
    internal static partial OsResult Close(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_get_info")]
    internal static partial OsResult GetInfo(uint handle, AdcInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_get_state")]
    internal static partial OsResult GetState(uint handle, AdcState* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_abort")]
    internal static partial OsResult Abort(uint handle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_read_raw")]
    internal static partial OsResult ReadRaw(uint handle, int* outRaw, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_read_uv")]
    internal static partial OsResult ReadUv(uint handle, int* outUv, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_sample_group_raw")]
    internal static partial OsResult SampleGroupRaw(
        uint handle,
        int* outRaw,
        uint count,
        OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_read_vref_uv")]
    internal static partial OsResult ReadVrefUv(uint handle, uint* outVrefUv, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_read_temp_mc")]
    internal static partial OsResult ReadTempMc(
        uint handle,
        uint vrefUv,
        int* outMc,
        OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_calibrate")]
    internal static partial OsResult Calibrate(uint handle, OsDeadline deadline);
}

internal static unsafe partial class NativeAdcStream
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_stream_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_stream_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_stream_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_stream_close")]
    internal static partial OsResult Close(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_stream_get_info")]
    internal static partial OsResult GetInfo(uint handle, AdcStreamInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_stream_get_state")]
    internal static partial OsResult GetState(uint handle, AdcStreamState* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_stream_read")]
    internal static partial OsResult Read(
        uint handle,
        ushort* samples,
        uint sampleCap,
        OsDeadline deadline,
        AdcStreamRxInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_adc_stream_abort")]
    internal static partial OsResult Abort(uint handle);
}

internal static unsafe partial class NativeDac
{
    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_open")]
    internal static partial OsResult Open(NativeAlias* alias, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_open_path")]
    internal static partial OsResult OpenPath(byte* path, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_open_device")]
    internal static partial OsResult OpenDevice(nint dev, uint* outHandle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_close")]
    internal static partial OsResult Close(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_abort")]
    internal static partial OsResult Abort(uint handle);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_get_info")]
    internal static partial OsResult GetInfo(uint handle, DacInfo* outInfo);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_get_state")]
    internal static partial OsResult GetState(uint handle, DacState* outState);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_write_raw")]
    internal static partial OsResult WriteRaw(uint handle, byte channel, uint rawCode);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_write_mv")]
    internal static partial OsResult WriteMv(uint handle, byte channel, uint millivolts);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_write_dual_raw")]
    internal static partial OsResult WriteDualRaw(uint handle, uint raw0, uint raw1);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_write_dual_mv")]
    internal static partial OsResult WriteDualMv(uint handle, uint mv0, uint mv1);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_read_output_raw")]
    internal static partial OsResult ReadOutputRaw(uint handle, byte channel, uint* outRaw);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_calibrate")]
    internal static partial OsResult Calibrate(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_stream_start_u16")]
    internal static partial OsResult StreamStartU16(
        uint handle,
        byte channel,
        ushort* samples,
        uint sampleCount,
        DacStreamMode mode);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_stream_start_dual")]
    internal static partial OsResult StreamStartDual(
        uint handle,
        uint* packedSamples,
        uint frameCount,
        DacStreamMode mode);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_stream_commit_region")]
    internal static partial OsResult StreamCommitRegion(
        uint handle,
        uint sampleOffset,
        uint sampleCount);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_stream_stop")]
    internal static partial OsResult StreamStop(uint handle, OsDeadline deadline);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_stream_alloc_u16")]
    internal static partial OsResult StreamAllocU16(
        uint handle,
        uint sampleCount,
        ushort** outBuf);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_stream_alloc_dual")]
    internal static partial OsResult StreamAllocDual(
        uint handle,
        uint frameCount,
        uint** outBuf);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_stream_free_u16")]
    internal static partial OsResult StreamFreeU16(ushort* buf);

    [LibraryImport(NativeLib.Name, EntryPoint = "os_dac_stream_free_dual")]
    internal static partial OsResult StreamFreeDual(uint* buf);
}
