/* Exhaustive C ABI layout exporter for automated C vs C# parity checks.
 * Exports sizeof, alignof, and key field offsets for Core, Platform, DMA,
 * Surface, Waitset, ABI bridge, and all 26 peripheral families.
 */

#include <dotnet_typed_sdk/abi_bridge.h>

#include <nuttx/typed/adc.h>
#include <nuttx/typed/adc_stream.h>
#include <nuttx/typed/block.h>
#include <nuttx/typed/can.h>
#include <nuttx/typed/crc.h>
#include <nuttx/typed/dac.h>
#include <nuttx/typed/display.h>
#include <nuttx/typed/dma.h>
#include <nuttx/typed/eth.h>
#include <nuttx/typed/gfx2d.h>
#include <nuttx/typed/gpio.h>
#include <nuttx/typed/i2c.h>
#include <nuttx/typed/input.h>
#include <nuttx/typed/jpeg.h>
#include <nuttx/typed/mtd.h>
#include <nuttx/typed/platform.h>
#include <nuttx/typed/pwm.h>
#include <nuttx/typed/rng.h>
#include <nuttx/typed/rtc.h>
#include <nuttx/typed/spi.h>
#include <nuttx/typed/surface.h>
#include <nuttx/typed/timer.h>
#include <nuttx/typed/types.h>
#include <nuttx/typed/uart.h>
#include <nuttx/typed/usb_bulk.h>
#include <nuttx/typed/usb_dev.h>
#include <nuttx/typed/usb_msc.h>
#include <nuttx/typed/usb_net.h>
#include <nuttx/typed/usb_serial.h>
#include <nuttx/typed/usb_spec.h>
#include <nuttx/typed/waitset.h>
#include <nuttx/typed/wdt.h>

#include <stdalign.h>
#include <stddef.h>
#include <stdint.h>
#include <string.h>

typedef struct os_dotnet_abi_entry
{
  const char *name;
  const char *field1_name;
  const char *field2_name;
  const char *field3_name;
  uint32_t    size;
  uint32_t    align;
  uint32_t    field1_off;
  uint32_t    field2_off;
  uint32_t    field3_off;
  uint32_t    reserved;
} os_dotnet_abi_entry;

#define ABI_0(T) \
  { #T, NULL, NULL, NULL, \
    (uint32_t)sizeof(T), (uint32_t)alignof(T), 0u, 0u, 0u, 0u }

#define ABI_1(T, f1) \
  { #T, #f1, NULL, NULL, \
    (uint32_t)sizeof(T), (uint32_t)alignof(T), \
    (uint32_t)offsetof(T, f1), 0u, 0u, 0u }

#define ABI_2(T, f1, f2) \
  { #T, #f1, #f2, NULL, \
    (uint32_t)sizeof(T), (uint32_t)alignof(T), \
    (uint32_t)offsetof(T, f1), (uint32_t)offsetof(T, f2), 0u, 0u }

#define ABI_3(T, f1, f2, f3) \
  { #T, #f1, #f2, #f3, \
    (uint32_t)sizeof(T), (uint32_t)alignof(T), \
    (uint32_t)offsetof(T, f1), (uint32_t)offsetof(T, f2), \
    (uint32_t)offsetof(T, f3), 0u }

static const os_dotnet_abi_entry k_abi_table[] =
{
  /* ===== Core / Platform / ABI Bridge ===== */
  ABI_3(os_result, code, domain, detail),
  ABI_1(os_deadline, monotonic_ns),
  ABI_3(os_memory_window, name, master_mask, cache_line_bytes),
  ABI_3(os_alias_entry, alias, optional, compatible),
  ABI_3(os_dotnet_device_info, name, handle, state),

  /* ===== DMA / Memory ===== */
  ABI_3(os_memory_topology, windows, cache_ops, heap_count),
  ABI_3(os_dma_heap_desc, name, master_mask, use_krn_heap),
  ABI_3(os_dma_heap_info, window_name, master_mask, preference),

  /* ===== Surface ===== */
  ABI_3(os_rect, x, width, height),
  ABI_3(os_surface_spec, width, height, format),
  ABI_3(os_surface, size_bytes, format, _cpu_band_croppable),

  /* ===== Waitset ===== */
  ABI_3(os_waitset_event, user_key, source_kind, entry),
  ABI_3(os_waitset_state, bound_count, wake_pending, aborted),

  /* ===== Generic Family Aliases ===== */
  ABI_2(os_gpio_alias, name, optional),
  ABI_2(os_uart_alias, name, optional),
  ABI_2(os_display_alias, name, optional),
  ABI_2(os_timer_alias, name, optional),

  /* ===== 1. GPIO ===== */
  ABI_3(os_gpio_event, timestamp_ns, edge, seq),
  ABI_3(os_gpio_info, direction, debounce_ms, active_low),
  ABI_1(os_gpio_state, edge_count),

  /* ===== 2. UART ===== */
  ABI_3(os_uart_line, baudrate, data_bits, stop_half_bits),
  ABI_3(os_uart_rx_info, bytes_read, flags, dropped_bytes),
  ABI_3(os_uart_info, initial_line, rx_ring_bytes, rx_enabled),
  ABI_3(os_uart_state, actual_line, rx_bytes, rx_unread_bytes),

  /* ===== 3. SPI ===== */
  ABI_3(os_spi_slave_config, cs_id, mode, lsb_first),
  ABI_3(os_spi_transfer_desc, tx_buf, len, keep_cs_active),
  ABI_3(os_spi_info, bus_max_hz, cs_id, lsb_first),
  ABI_3(os_spi_state, tx_bytes, actual_hz, busy),

  /* ===== 4. I2C ===== */
  ABI_1(os_i2c_slave_config, addr),
  ABI_3(os_i2c_msg, dir, tx_buf, len),
  ABI_3(os_i2c_info, speed_hz, addr, auto_recover),
  ABI_3(os_i2c_state, tx_count, timeout_count, bus_busy),

  /* ===== 5. CAN ===== */
  ABI_3(os_can_frame, timestamp_ns, data, reserved),
  ABI_3(os_can_filter, id_type, action, id2),
  ABI_3(os_can_global_filter, non_matching_std, reject_remote_std, reject_remote_ext),
  ABI_3(os_can_info, nominal_bps, max_payload_bytes, brs_enabled),
  ABI_3(os_can_state, bus_state, rx_frames, bus_off_count),

  /* ===== 6. PWM ===== */
  ABI_3(os_pwm_info, timer_clk_hz, polarity, period_mutable),
  ABI_3(os_pwm_state, actual_period_ns, actual_duty_ppm, running),

  /* ===== 7. ADC ===== */
  ABI_3(os_adc_info, resolution_bits, internal_kind, vref_uv),
  ABI_3(os_adc_state, sample_count, error_count, calibrated),

  /* ===== 8. ADC Stream ===== */
  ABI_3(os_adc_stream_rx_info, frames_read, dropped_frames, flags),
  ABI_3(os_adc_stream_info, resolution_bits, full_scale_code, ring_frames),
  ABI_3(os_adc_stream_state, total_frames, queued_frames, calibrated),

  /* ===== 9. DAC ===== */
  ABI_3(os_dac_info, caps, max_stream_samples, output_modes),
  ABI_3(os_dac_state, single_write_count, stream_state, stream_dual),

  /* ===== 10. DISPLAY ===== */
  ABI_3(os_display_layer_cfg, surface, dst, color_key_enable),
  ABI_3(os_display_info, width, default_format, max_layers),
  ABI_3(os_display_state, power, frame_count, present_drops),

  /* ===== 11. GFX2D ===== */
  ABI_1(os_gfx2d_cmd_fill, color_argb8888),
  ABI_3(os_gfx2d_cmd_fill_blend, bg, color_argb8888, bg_y),
  ABI_3(os_gfx2d_cmd_blit, src, alpha_mode, alpha),
  ABI_3(os_gfx2d_cmd_blend, fg, bg_x, fg_alpha),
  ABI_3(os_gfx2d_cmd_blend_bg, fg, fg_alpha_mode, fg_alpha),
  ABI_3(os_gfx2d_cmd_mask_blend, mask, color_argb8888, bg_y),
  ABI_3(os_gfx2d_cmd, op, dst, u),
  ABI_3(os_gfx2d_info, caps, max_width, batch_chunk_size),
  ABI_3(os_gfx2d_state, op_count, open_sessions, faulted),

  /* ===== 12. JPEG ===== */
  ABI_3(os_jpeg_image_info, chroma, width, hw_decodable),
  ABI_3(os_jpeg_decode_opts, dst_x, dst_y, clip_to_dst),
  ABI_3(os_jpeg_encode_opts, chroma, src_rect, quality),
  ABI_3(os_jpeg_info, caps, max_width, src_align_bytes),
  ABI_3(os_jpeg_state, decode_count, open_sessions, faulted),

  /* ===== 13. INPUT ===== */
  ABI_3(os_input_event, ts_us, code, flags),
  ABI_3(os_input_touch_point, x, slot_id, active),
  ABI_3(os_input_touch_snapshot, ts_us, count, points),
  ABI_3(os_input_transform, swap_xy, invert_x, invert_y),
  ABI_3(os_input_info, caps, raw_width, default_transform_flags),
  ABI_3(os_input_state, event_count, logical_width, faulted),

  /* ===== 14. USB DEV ===== */
  ABI_3(os_usb_setup_packet, bm_request_type, w_value, w_length),
  ABI_3(os_usb_dev_info, vid, max_speed, dma_enabled),
  ABI_3(os_usb_dev_state_info, state, event_seq, ep_error_count),

  /* ===== 15. USB SERIAL ===== */
  ABI_3(os_usb_serial_line_coding, baudrate, stop_bits, data_bits),
  ABI_3(os_usb_serial_info, rx_ring_bytes, interface_number, require_dtr),
  ABI_3(os_usb_serial_state, configured, line, tx_bytes),

  /* ===== 16. USB BULK ===== */
  ABI_3(os_usb_bulk_info, rx_buf_bytes, max_packet_size, out_ep),
  ABI_3(os_usb_bulk_state, configured, rx_bytes, rx_error_count),

  /* ===== 17. USB MSC ===== */
  ABI_3(os_usb_msc_info, io_buf_bytes, vendor, revision),
  ABI_3(os_usb_msc_state, configured, sector_count, reset_count),
  ABI_2(os_usb_msc_service_config, priority, stack_bytes),

  /* ===== 18. USB NET ===== */
  ABI_3(os_usb_net_info, ifname, mtu, ntb_out_max_bytes),
  ABI_3(os_usb_net_state, configured, rx_frames, link_changes),

  /* ===== 19. TIMER ===== */
  ABI_3(os_timer_event, monotonic_ns, events, seq),
  ABI_3(os_timer_encoder_sample, position, direction, overflow_irqs),
  ABI_3(os_timer_capture_sample, timestamp_ticks, duty_ppm, overcapture_count),
  ABI_3(os_timer_info, caps, tick_hz, period_mutable),
  ABI_3(os_timer_state, desired_period_ns, active_mode, listener_bound),

  /* ===== 20. RTC ===== */
  ABI_3(os_rtc_time, year, second, subsec_ns),
  ABI_3(os_rtc_alarm_config, mode, match_mask, time),
  ABI_3(os_rtc_alarm_event, monotonic_ns, seq, alarm_id),
  ABI_3(os_rtc_info, caps, min_year, sync_wall_clock),
  ABI_3(os_rtc_state, alarm_armed_mask, calendar_valid, open_sessions),

  /* ===== 21. WDT ===== */
  ABI_3(os_wdt_config, timeout_us, window_min_us, pretimeout_us),
  ABI_3(os_wdt_info, min_timeout_us, caps, debug_freeze_enabled),
  ABI_3(os_wdt_state, last_feed_us, pretimeout_count, running),

  /* ===== 22. CRC ===== */
  ABI_3(os_crc_config, poly, width_bits, reflect_out),
  ABI_3(os_crc_stream, bytes, cfg, magic),
  ABI_3(os_crc_info, width_mask, default_poly, slice_bytes),
  ABI_3(os_crc_state, total_bytes, open_sessions, timeout_count),

  /* ===== 23. RNG ===== */
  ABI_3(os_rng_info, caps, word_bytes, slice_bytes),
  ABI_3(os_rng_state, total_bytes, seed_error_count, timeout_count),

  /* ===== 24. MTD ===== */
  ABI_3(os_mtd_info, total_bytes, jedec_id, caps),
  ABI_3(os_mtd_xip_view, base, size_bytes, executable),
  ABI_3(os_mtd_state, read_bytes, error_count, xip_active),

  /* ===== 25. BLOCK ===== */
  ABI_3(os_block_info, sector_count, media_kind, product_name),
  ABI_3(os_block_state, read_sectors, media_generation, vfs_mounted),
  ABI_3(os_block_media_state, present, vfs_mounted, vfs_path),
  ABI_3(os_block_automount_info, dev_path, running, last_mount_errno),

  /* ===== 26. ETH ===== */
  ABI_3(os_eth_info, ifname, phy_id, rx_desc_count),
  ABI_3(os_eth_state, ifup, rx_frames, link_changes)
};

OS_DOTNET_ABI_EXPORT uint32_t os_dotnet_test_abi_check_count(void)
{
  return (uint32_t)(sizeof(k_abi_table) / sizeof(k_abi_table[0]));
}

OS_DOTNET_ABI_EXPORT int32_t os_dotnet_test_abi_check_at(
  uint32_t index,
  os_dotnet_abi_entry *out)
{
  if (out == NULL || index >= (uint32_t)(sizeof(k_abi_table) / sizeof(k_abi_table[0])))
    {
      return -1;
    }

  *out = k_abi_table[index];
  return 0;
}
