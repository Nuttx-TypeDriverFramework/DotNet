/* Stateless C11 ABI bridge implementation for DotNet.typed-sdk. */

#include <dotnet_typed_sdk/abi_bridge.h>

#ifndef __NuttX__
#  ifndef CONFIG_OS_ADC_STREAM
#    define CONFIG_OS_ADC_STREAM 1
#  endif
#  ifndef CONFIG_OS_BLOCK
#    define CONFIG_OS_BLOCK 1
#  endif
#  ifndef CONFIG_OS_CAN
#    define CONFIG_OS_CAN 1
#  endif
#  ifndef CONFIG_OS_DAC
#    define CONFIG_OS_DAC 1
#  endif
#  ifndef CONFIG_OS_DISPLAY
#    define CONFIG_OS_DISPLAY 1
#  endif
#  ifndef CONFIG_OS_ETH
#    define CONFIG_OS_ETH 1
#  endif
#  ifndef CONFIG_OS_GPIO
#    define CONFIG_OS_GPIO 1
#  endif
#  ifndef CONFIG_OS_INPUT
#    define CONFIG_OS_INPUT 1
#  endif
#  ifndef CONFIG_OS_RTC
#    define CONFIG_OS_RTC 1
#  endif
#  ifndef CONFIG_OS_TIMER
#    define CONFIG_OS_TIMER 1
#  endif
#  ifndef CONFIG_OS_UART
#    define CONFIG_OS_UART 1
#  endif
#  ifndef CONFIG_OS_USB_BULK
#    define CONFIG_OS_USB_BULK 1
#  endif
#  ifndef CONFIG_OS_USB_DEV
#    define CONFIG_OS_USB_DEV 1
#  endif
#  ifndef CONFIG_OS_USB_MSC
#    define CONFIG_OS_USB_MSC 1
#  endif
#  ifndef CONFIG_OS_USB_NET
#    define CONFIG_OS_USB_NET 1
#  endif
#  ifndef CONFIG_OS_USB_SERIAL
#    define CONFIG_OS_USB_SERIAL 1
#  endif
#  ifndef CONFIG_OS_WDT
#    define CONFIG_OS_WDT 1
#  endif
#endif

#include <nuttx/typed/surface.h>
#include <nuttx/typed/waitset_adapters.h>

#include <stddef.h>
#include <string.h>

_Static_assert(sizeof(os_dotnet_device_info) == (2u * sizeof(uintptr_t) + 8u),
               "os_dotnet_device_info must have zero implicit padding");
_Static_assert(sizeof(os_dotnet_waitset_adapter_kind) == 4u,
               "os_dotnet_waitset_adapter_kind must be 4 bytes");

static inline os_result os_dotnet_res(uint16_t code, uint8_t domain)
{
  os_result r = { code, domain, 0u, 0u };
  return r;
}

static os_result fill_device_info(const os_device_desc *dev,
                                  os_dotnet_device_info *out)
{
  if (out == NULL)
    {
      return os_dotnet_res(OS_INVALID_ARGUMENT, OS_DOMAIN_PLATFORM);
    }

  memset(out, 0, sizeof(*out));
  if (dev == NULL)
    {
      return os_dotnet_res(OS_NOT_FOUND, OS_DOMAIN_PLATFORM);
    }

  out->name = dev->name;
  out->handle = dev;
  out->family = (uint32_t)dev->family;
  out->state = (uint32_t)os_device_state_load_acq(dev);
  return OS_RESULT_OK;
}

/* ===== DTB / Device Metadata Query Bridge ===== */

OS_DOTNET_ABI_EXPORT os_result os_dotnet_device_info_at(
  uint32_t index,
  os_dotnet_device_info *out)
{
  if (out == NULL)
    {
      return os_dotnet_res(OS_INVALID_ARGUMENT, OS_DOMAIN_PLATFORM);
    }

  return fill_device_info(os_platform_device_at(index), out);
}

OS_DOTNET_ABI_EXPORT os_result os_dotnet_device_info_find(
  const char *name,
  os_dotnet_device_info *out)
{
  if (out != NULL)
    {
      memset(out, 0, sizeof(*out));
    }

  if (name == NULL || out == NULL)
    {
      return os_dotnet_res(OS_INVALID_ARGUMENT, OS_DOMAIN_PLATFORM);
    }

  return fill_device_info(os_platform_find_by_name(name), out);
}

OS_DOTNET_ABI_EXPORT os_result os_dotnet_device_info_from_handle(
  const os_device_desc *dev,
  os_dotnet_device_info *out)
{
  if (out != NULL)
    {
      memset(out, 0, sizeof(*out));
    }

  if (dev == NULL || out == NULL)
    {
      return os_dotnet_res(OS_INVALID_ARGUMENT, OS_DOMAIN_PLATFORM);
    }

  return fill_device_info(dev, out);
}

OS_DOTNET_ABI_EXPORT os_result os_dotnet_chosen_console(
  os_dotnet_device_info *out)
{
  if (out == NULL)
    {
      return os_dotnet_res(OS_INVALID_ARGUMENT, OS_DOMAIN_PLATFORM);
    }

  return fill_device_info(os_platform_chosen_console(), out);
}

OS_DOTNET_ABI_EXPORT os_result os_dotnet_default_dtb(
  const uint8_t **out_blob,
  uint32_t *out_size)
{
  const os_platform_boot_desc *desc;

  if (out_blob != NULL)
    {
      *out_blob = NULL;
    }

  if (out_size != NULL)
    {
      *out_size = 0u;
    }

  if (out_blob == NULL || out_size == NULL)
    {
      return os_dotnet_res(OS_INVALID_ARGUMENT, OS_DOMAIN_PLATFORM);
    }

  desc = os_platform_current_boot_desc();
  if (desc == NULL || desc->default_dtb == NULL || desc->default_dtb_size == 0u)
    {
      return os_dotnet_res(OS_NOT_FOUND, OS_DOMAIN_PLATFORM);
    }

  *out_blob = desc->default_dtb;
  *out_size = desc->default_dtb_size;
  return OS_RESULT_OK;
}

OS_DOTNET_ABI_EXPORT os_result os_dotnet_expected_fingerprint(
  uint8_t out_fp[OS_DTB_FINGERPRINT_BYTES])
{
  const os_platform_boot_desc *desc;

  if (out_fp == NULL)
    {
      return os_dotnet_res(OS_INVALID_ARGUMENT, OS_DOMAIN_PLATFORM);
    }

  memset(out_fp, 0, OS_DTB_FINGERPRINT_BYTES);
  desc = os_platform_current_boot_desc();
  if (desc == NULL)
    {
      return os_dotnet_res(OS_NOT_FOUND, OS_DOMAIN_PLATFORM);
    }

  memcpy(out_fp, desc->expected_fingerprint, OS_DTB_FINGERPRINT_BYTES);
  return OS_RESULT_OK;
}

OS_DOTNET_ABI_EXPORT uint32_t os_dotnet_overlay_max_bytes(void)
{
  return (uint32_t)OS_PLATFORM_OVERLAY_MAX_BYTES;
}

/* ===== Runtime ABI Size Queries ===== */

OS_DOTNET_ABI_EXPORT uint32_t os_dotnet_surface_size(void)
{
  return (uint32_t)sizeof(os_surface);
}

OS_DOTNET_ABI_EXPORT void os_dotnet_waitset_sizes(
  uint32_t *out_ws_bytes,
  uint32_t *out_entry_bytes)
{
  if (out_ws_bytes != NULL)
    {
      *out_ws_bytes = (uint32_t)sizeof(os_waitset);
    }

  if (out_entry_bytes != NULL)
    {
      *out_entry_bytes = (uint32_t)sizeof(os_waitset_entry);
    }
}

OS_DOTNET_ABI_EXPORT uint32_t os_dotnet_waitset_adapter_size(
  uint32_t adapter_kind)
{
  switch (adapter_kind)
    {
#if !defined(__NuttX__) || defined(CONFIG_OS_UART)
      case OS_DOTNET_WS_UART:
        return (uint32_t)sizeof(os_waitset_uart);
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_CAN)
      case OS_DOTNET_WS_CAN:
        return (uint32_t)sizeof(os_waitset_can);
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_ADC_STREAM)
      case OS_DOTNET_WS_ADC_STREAM:
        return (uint32_t)sizeof(os_waitset_adc_stream);
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_INPUT)
      case OS_DOTNET_WS_INPUT:
        return (uint32_t)sizeof(os_waitset_input);
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_USB_SERIAL)
      case OS_DOTNET_WS_USB_SERIAL:
        return (uint32_t)sizeof(os_waitset_usb_serial);
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_USB_BULK)
      case OS_DOTNET_WS_USB_BULK:
        return (uint32_t)sizeof(os_waitset_usb_bulk);
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_RTC)
      case OS_DOTNET_WS_RTC:
        return (uint32_t)sizeof(os_waitset_rtc);
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_GPIO)
      case OS_DOTNET_WS_GPIO:
        return (uint32_t)sizeof(os_waitset_gpio);
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_TIMER)
      case OS_DOTNET_WS_TIMER:
        return (uint32_t)sizeof(os_waitset_timer);
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_WDT)
      case OS_DOTNET_WS_WDT:
        return (uint32_t)sizeof(os_waitset_wdt);
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_DAC)
      case OS_DOTNET_WS_DAC:
        return (uint32_t)sizeof(os_waitset_dac);
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_DISPLAY)
      case OS_DOTNET_WS_DISPLAY:
        return (uint32_t)sizeof(os_waitset_display);
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_ETH)
      case OS_DOTNET_WS_ETH:
        return (uint32_t)sizeof(os_waitset_eth);
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_USB_NET)
      case OS_DOTNET_WS_USB_NET:
        return (uint32_t)sizeof(os_waitset_usb_net);
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_USB_MSC)
      case OS_DOTNET_WS_USB_MSC:
        return (uint32_t)sizeof(os_waitset_usb_msc);
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_USB_DEV)
      case OS_DOTNET_WS_USB_DEV_WATCH:
        return (uint32_t)sizeof(os_waitset_usb_dev_watch);
#endif
#if !defined(__NuttX__) || defined(CONFIG_OS_BLOCK)
      case OS_DOTNET_WS_BLOCK:
        return (uint32_t)sizeof(os_waitset_block);
      case OS_DOTNET_WS_BLOCK_WATCH:
        return (uint32_t)sizeof(os_waitset_block_watch);
#endif
      default:
        return 0u;
    }
}

/* ===== Waitset Adapter Thin Exports (18 Adapters) ===== */

#define _OS_DOTNET_DEFINE_HANDLE_ADAPTER(fam, htype)                        \
  _Static_assert(offsetof(os_waitset_##fam, entry) == 0u,                   \
                 "os_waitset_" #fam ".entry must be at offset 0");          \
  _Static_assert(_Alignof(os_waitset_##fam) <= _Alignof(os_waitset_entry),  \
                 "adapter alignment must not exceed os_waitset_entry");     \
  OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_##fam##_bind(            \
    os_waitset *ws,                                                         \
    os_waitset_entry *adapter,                                              \
    htype h,                                                                \
    uint32_t event_mask,                                                    \
    uint64_t user_key,                                                      \
    uint32_t flags)                                                         \
  {                                                                         \
    return os_waitset_##fam##_bind(ws, (os_waitset_##fam *)adapter, h,      \
                                   event_mask, user_key, flags);            \
  }                                                                         \
                                                                            \
  OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_##fam##_unbind(          \
    os_waitset_entry *adapter)                                              \
  {                                                                         \
    return os_waitset_##fam##_unbind((os_waitset_##fam *)adapter);          \
  }

/* Watch adapters validate arguments before resolving transient path strings to
 * immortal os_device_desc *, then delegate to *_bind_device so unbind never
 * touches caller-owned string memory.
 */
#define _OS_DOTNET_DEFINE_WATCH_ADAPTER(fam, family_enum, all_mask,         \
                                        state_type)                         \
  _Static_assert(offsetof(os_waitset_##fam, entry) == 0u,                   \
                 "os_waitset_" #fam ".entry must be at offset 0");          \
  _Static_assert(_Alignof(os_waitset_##fam) <= _Alignof(os_waitset_entry),  \
                 "adapter alignment must not exceed os_waitset_entry");     \
  OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_##fam##_bind_device(     \
    os_waitset *ws,                                                         \
    os_waitset_entry *adapter,                                              \
    const os_device_desc *dev,                                              \
    uint32_t event_mask,                                                    \
    uint64_t user_key,                                                      \
    uint32_t flags,                                                         \
    state_type *out_initial)                                                \
  {                                                                         \
    return os_waitset_##fam##_bind_device(ws, (os_waitset_##fam *)adapter,  \
                                          dev, event_mask, user_key, flags, \
                                          out_initial);                     \
  }                                                                         \
                                                                            \
  OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_##fam##_bind_path(       \
    os_waitset *ws,                                                         \
    os_waitset_entry *adapter,                                              \
    const char *path,                                                       \
    uint32_t event_mask,                                                    \
    uint64_t user_key,                                                      \
    uint32_t flags,                                                         \
    state_type *out_initial)                                                \
  {                                                                         \
    const os_device_desc *dev = NULL;                                       \
                                                                            \
    if (out_initial != NULL)                                                \
      {                                                                     \
        memset(out_initial, 0, sizeof(*out_initial));                       \
      }                                                                     \
                                                                            \
    if (ws == NULL || adapter == NULL || path == NULL ||                    \
        event_mask == 0u || (event_mask & ~(uint32_t)(all_mask)) != 0u ||   \
        (flags & ~OS_WAITSET_FLAG_ALL) != 0u)                               \
      {                                                                     \
        return os_dotnet_res(OS_INVALID_ARGUMENT, OS_DOMAIN_CORE);          \
      }                                                                     \
                                                                            \
    OS_TRY(os_platform_resolve_path(path, (family_enum), &dev));            \
    return os_waitset_##fam##_bind_device(ws, (os_waitset_##fam *)adapter,  \
                                          dev, event_mask, user_key, flags, \
                                          out_initial);                     \
  }                                                                         \
                                                                            \
  OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_##fam##_unbind(          \
    os_waitset_entry *adapter)                                              \
  {                                                                         \
    return os_waitset_##fam##_unbind((os_waitset_##fam *)adapter);          \
  }

#if !defined(__NuttX__) || defined(CONFIG_OS_UART)
_OS_DOTNET_DEFINE_HANDLE_ADAPTER(uart, os_uart)
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_CAN)
_OS_DOTNET_DEFINE_HANDLE_ADAPTER(can, os_can)
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_ADC_STREAM)
_OS_DOTNET_DEFINE_HANDLE_ADAPTER(adc_stream, os_adc_stream)
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_INPUT)
_OS_DOTNET_DEFINE_HANDLE_ADAPTER(input, os_input)
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_USB_SERIAL)
_OS_DOTNET_DEFINE_HANDLE_ADAPTER(usb_serial, os_usb_serial)
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_USB_BULK)
_OS_DOTNET_DEFINE_HANDLE_ADAPTER(usb_bulk, os_usb_bulk)
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_RTC)
_OS_DOTNET_DEFINE_HANDLE_ADAPTER(rtc, os_rtc)
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_GPIO)
_OS_DOTNET_DEFINE_HANDLE_ADAPTER(gpio, os_gpio)
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_TIMER)
_OS_DOTNET_DEFINE_HANDLE_ADAPTER(timer, os_timer)
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_WDT)
_Static_assert(offsetof(os_waitset_wdt, entry) == 0u,
               "os_waitset_wdt.entry must be at offset 0");
_Static_assert(_Alignof(os_waitset_wdt) <= _Alignof(os_waitset_entry),
               "adapter alignment must not exceed os_waitset_entry");

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_wdt_bind(
  os_waitset *ws,
  os_waitset_entry *adapter,
  os_wdt h,
  uint64_t user_key,
  uint32_t flags)
{
  return os_waitset_wdt_bind(ws, (os_waitset_wdt *)adapter, h, user_key,
                             flags);
}

OS_DOTNET_ABI_EXPORT os_result os_dotnet_waitset_wdt_unbind(
  os_waitset_entry *adapter)
{
  return os_waitset_wdt_unbind((os_waitset_wdt *)adapter);
}
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_DAC)
_OS_DOTNET_DEFINE_HANDLE_ADAPTER(dac, os_dac)
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_DISPLAY)
_OS_DOTNET_DEFINE_HANDLE_ADAPTER(display, os_display)
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_ETH)
_OS_DOTNET_DEFINE_HANDLE_ADAPTER(eth, os_eth)
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_USB_NET)
_OS_DOTNET_DEFINE_HANDLE_ADAPTER(usb_net, os_usb_net)
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_USB_MSC)
_OS_DOTNET_DEFINE_HANDLE_ADAPTER(usb_msc, os_usb_msc)
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_USB_DEV)
_OS_DOTNET_DEFINE_WATCH_ADAPTER(usb_dev_watch,
                                OS_FAMILY_USB_DEV,
                                OS_USB_DEV_EV_ALL,
                                os_usb_dev_state_info)
#endif

#if !defined(__NuttX__) || defined(CONFIG_OS_BLOCK)
_OS_DOTNET_DEFINE_HANDLE_ADAPTER(block, os_block)
_OS_DOTNET_DEFINE_WATCH_ADAPTER(block_watch,
                                OS_FAMILY_BLOCK,
                                OS_BLOCK_EV_ALL,
                                os_block_media_state)
#endif

#undef _OS_DOTNET_DEFINE_HANDLE_ADAPTER
#undef _OS_DOTNET_DEFINE_WATCH_ADAPTER
