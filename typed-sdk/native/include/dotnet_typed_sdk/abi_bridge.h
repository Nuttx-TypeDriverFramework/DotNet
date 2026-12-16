/* Stateless C11 ABI bridge for the DotNet.typed-sdk (.NET NativeAOT) module.
 *
 * Exposes:
 *   1. Opaque DTB / os_device_desc metadata queries (acquire-ordered state load)
 *   2. Runtime sizeof queries for os_surface, os_waitset, os_waitset_entry,
 *      and all 18 waitset adapters (eliminating 32/64-bit layout guesswork)
 *   3. Thin C symbol exports wrapping <nuttx/typed/waitset_adapters.h> static
 *      inline adapters (conditionally compiled per CONFIG_OS_<FAM> on NuttX)
 */

#ifndef __DOTNET_TYPED_SDK_ABI_BRIDGE_H
#define __DOTNET_TYPED_SDK_ABI_BRIDGE_H

#ifdef __NuttX__
#  include <nuttx/config.h>
#elif defined(__has_include)
#  if __has_include(<nuttx/config.h>)
#    include <nuttx/config.h>
#  endif
#endif

#include <nuttx/typed/platform.h>
#include <nuttx/typed/waitset.h>

#if !defined(__NuttX__) || defined(CONFIG_OS_ADC_STREAM)
#  include <nuttx/typed/adc_stream.h>
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_BLOCK)
#  include <nuttx/typed/block.h>
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_CAN)
#  include <nuttx/typed/can.h>
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_DAC)
#  include <nuttx/typed/dac.h>
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_DISPLAY)
#  include <nuttx/typed/display.h>
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_ETH)
#  include <nuttx/typed/eth.h>
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_GPIO)
#  include <nuttx/typed/gpio.h>
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_INPUT)
#  include <nuttx/typed/input.h>
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_RTC)
#  include <nuttx/typed/rtc.h>
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_TIMER)
#  include <nuttx/typed/timer.h>
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_UART)
#  include <nuttx/typed/uart.h>
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_USB_BULK)
#  include <nuttx/typed/usb_bulk.h>
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_USB_DEV)
#  include <nuttx/typed/usb_dev.h>
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_USB_MSC)
#  include <nuttx/typed/usb_msc.h>
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_USB_NET)
#  include <nuttx/typed/usb_net.h>
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_USB_SERIAL)
#  include <nuttx/typed/usb_serial.h>
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_WDT)
#  include <nuttx/typed/wdt.h>
#endif

#include <stdint.h>

#ifndef OS_DOTNET_ABI_EXPORT
#  define OS_DOTNET_ABI_EXPORT
#endif

#ifdef __cplusplus
extern "C" {
#endif

/* Blittable snapshot of an immortal DTB os_device_desc node. */
typedef struct os_dotnet_device_info
{
  const char           *name;
  const os_device_desc *handle;
  uint32_t              family;
  uint32_t              state;
} os_dotnet_device_info;

/* Stable ABI discriminator for os_dotnet_waitset_adapter_size(). */
typedef enum os_dotnet_waitset_adapter_kind
{
  OS_DOTNET_WS_UART          = 1u,
  OS_DOTNET_WS_CAN           = 2u,
  OS_DOTNET_WS_ADC_STREAM    = 3u,
  OS_DOTNET_WS_INPUT         = 4u,
  OS_DOTNET_WS_USB_SERIAL    = 5u,
  OS_DOTNET_WS_USB_BULK      = 6u,
  OS_DOTNET_WS_RTC           = 7u,
  OS_DOTNET_WS_GPIO          = 8u,
  OS_DOTNET_WS_TIMER         = 9u,
  OS_DOTNET_WS_WDT           = 10u,
  OS_DOTNET_WS_DAC           = 11u,
  OS_DOTNET_WS_DISPLAY       = 12u,
  OS_DOTNET_WS_ETH           = 13u,
  OS_DOTNET_WS_USB_NET       = 14u,
  OS_DOTNET_WS_USB_MSC       = 15u,
  OS_DOTNET_WS_USB_DEV_WATCH = 16u,
  OS_DOTNET_WS_BLOCK         = 17u,
  OS_DOTNET_WS_BLOCK_WATCH   = 18u
} os_dotnet_waitset_adapter_kind;

/* ===== DTB / Device Metadata Query Bridge ===== */

OS_DOTNET_ABI_EXPORT os_result os_dotnet_device_info_at(
  uint32_t index,
  os_dotnet_device_info *out);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_device_info_find(
  const char *name,
  os_dotnet_device_info *out);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_device_info_from_handle(
  const os_device_desc *dev,
  os_dotnet_device_info *out);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_chosen_console(
  os_dotnet_device_info *out);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_default_dtb(
  const uint8_t **out_blob,
  uint32_t *out_size);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_expected_fingerprint(
  uint8_t out_fp[OS_DTB_FINGERPRINT_BYTES]);

OS_DOTNET_ABI_EXPORT uint32_t os_dotnet_overlay_max_bytes(void);

/* ===== Runtime ABI Size Queries ===== */

OS_DOTNET_ABI_EXPORT uint32_t os_dotnet_surface_size(void);

OS_DOTNET_ABI_EXPORT void os_dotnet_waitset_sizes(
  uint32_t *out_ws_bytes,
  uint32_t *out_entry_bytes);

OS_DOTNET_ABI_EXPORT uint32_t os_dotnet_waitset_adapter_size(
  uint32_t adapter_kind);

/* ===== Waitset Adapter Thin Exports (18 Adapters) ===== */

#if !defined(__NuttX__) || defined(CONFIG_OS_UART)
OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_uart_bind(
  os_waitset *ws,
  os_waitset_entry *adapter,
  os_uart h,
  uint32_t event_mask,
  uint64_t user_key,
  uint32_t flags);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_uart_unbind(
  os_waitset_entry *adapter);
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_CAN)
OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_can_bind(
  os_waitset *ws,
  os_waitset_entry *adapter,
  os_can h,
  uint32_t event_mask,
  uint64_t user_key,
  uint32_t flags);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_can_unbind(
  os_waitset_entry *adapter);
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_ADC_STREAM)
OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_adc_stream_bind(
  os_waitset *ws,
  os_waitset_entry *adapter,
  os_adc_stream h,
  uint32_t event_mask,
  uint64_t user_key,
  uint32_t flags);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_adc_stream_unbind(
  os_waitset_entry *adapter);
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_INPUT)
OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_input_bind(
  os_waitset *ws,
  os_waitset_entry *adapter,
  os_input h,
  uint32_t event_mask,
  uint64_t user_key,
  uint32_t flags);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_input_unbind(
  os_waitset_entry *adapter);
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_USB_SERIAL)
OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_usb_serial_bind(
  os_waitset *ws,
  os_waitset_entry *adapter,
  os_usb_serial h,
  uint32_t event_mask,
  uint64_t user_key,
  uint32_t flags);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_usb_serial_unbind(
  os_waitset_entry *adapter);
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_USB_BULK)
OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_usb_bulk_bind(
  os_waitset *ws,
  os_waitset_entry *adapter,
  os_usb_bulk h,
  uint32_t event_mask,
  uint64_t user_key,
  uint32_t flags);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_usb_bulk_unbind(
  os_waitset_entry *adapter);
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_RTC)
OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_rtc_bind(
  os_waitset *ws,
  os_waitset_entry *adapter,
  os_rtc h,
  uint32_t event_mask,
  uint64_t user_key,
  uint32_t flags);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_rtc_unbind(
  os_waitset_entry *adapter);
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_GPIO)
OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_gpio_bind(
  os_waitset *ws,
  os_waitset_entry *adapter,
  os_gpio h,
  uint32_t event_mask,
  uint64_t user_key,
  uint32_t flags);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_gpio_unbind(
  os_waitset_entry *adapter);
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_TIMER)
OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_timer_bind(
  os_waitset *ws,
  os_waitset_entry *adapter,
  os_timer h,
  uint32_t event_mask,
  uint64_t user_key,
  uint32_t flags);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_timer_unbind(
  os_waitset_entry *adapter);
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_WDT)
OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_wdt_bind(
  os_waitset *ws,
  os_waitset_entry *adapter,
  os_wdt h,
  uint64_t user_key,
  uint32_t flags);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_wdt_unbind(
  os_waitset_entry *adapter);
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_DAC)
OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_dac_bind(
  os_waitset *ws,
  os_waitset_entry *adapter,
  os_dac h,
  uint32_t event_mask,
  uint64_t user_key,
  uint32_t flags);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_dac_unbind(
  os_waitset_entry *adapter);
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_DISPLAY)
OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_display_bind(
  os_waitset *ws,
  os_waitset_entry *adapter,
  os_display h,
  uint32_t event_mask,
  uint64_t user_key,
  uint32_t flags);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_display_unbind(
  os_waitset_entry *adapter);
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_ETH)
OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_eth_bind(
  os_waitset *ws,
  os_waitset_entry *adapter,
  os_eth h,
  uint32_t event_mask,
  uint64_t user_key,
  uint32_t flags);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_eth_unbind(
  os_waitset_entry *adapter);
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_USB_NET)
OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_usb_net_bind(
  os_waitset *ws,
  os_waitset_entry *adapter,
  os_usb_net h,
  uint32_t event_mask,
  uint64_t user_key,
  uint32_t flags);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_usb_net_unbind(
  os_waitset_entry *adapter);
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_USB_MSC)
OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_usb_msc_bind(
  os_waitset *ws,
  os_waitset_entry *adapter,
  os_usb_msc h,
  uint32_t event_mask,
  uint64_t user_key,
  uint32_t flags);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_usb_msc_unbind(
  os_waitset_entry *adapter);
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_USB_DEV)
OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_usb_dev_watch_bind_device(
  os_waitset *ws,
  os_waitset_entry *adapter,
  const os_device_desc *dev,
  uint32_t event_mask,
  uint64_t user_key,
  uint32_t flags,
  os_usb_dev_state_info *out_initial);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_usb_dev_watch_bind_path(
  os_waitset *ws,
  os_waitset_entry *adapter,
  const char *path,
  uint32_t event_mask,
  uint64_t user_key,
  uint32_t flags,
  os_usb_dev_state_info *out_initial);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_usb_dev_watch_unbind(
  os_waitset_entry *adapter);
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_BLOCK)
OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_block_bind(
  os_waitset *ws,
  os_waitset_entry *adapter,
  os_block h,
  uint32_t event_mask,
  uint64_t user_key,
  uint32_t flags);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_block_unbind(
  os_waitset_entry *adapter);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_block_watch_bind_device(
  os_waitset *ws,
  os_waitset_entry *adapter,
  const os_device_desc *dev,
  uint32_t event_mask,
  uint64_t user_key,
  uint32_t flags,
  os_block_media_state *out_initial);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_block_watch_bind_path(
  os_waitset *ws,
  os_waitset_entry *adapter,
  const char *path,
  uint32_t event_mask,
  uint64_t user_key,
  uint32_t flags,
  os_block_media_state *out_initial);

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_block_watch_unbind(
  os_waitset_entry *adapter);
#endif

#ifdef __cplusplus
}
#endif

#endif /* __DOTNET_TYPED_SDK_ABI_BRIDGE_H */
