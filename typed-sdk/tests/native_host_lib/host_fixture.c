/* Resettable real Host firmware environment fixture for NuttX.Typed.Tests.
 *
 * Boots the real typed driver framework via os_platform_boot() using a valid
 * standard FDT default_dtb, configures a 4-window DMA memory topology
 * (AXI_SRAM, D2_SRAM12 split across 2 shard heaps, SDRAM unmounted for Path B
 * dynamic RegisterHeap/UnregisterHeap testing, and FLASH_RO for RO surface
 * wrapping), registers real mock backends for GPIO, UART, CRC, RNG, TIMER,
 * RTC, DISPLAY, and GFX2D, and provides valid & corrupted overlay DTBs plus
 * ISR/event injection helpers.
 */

#define OS_TYPED_ALLOW_STORAGE_HEADERS 1

#include <dotnet_typed_sdk/abi_bridge.h>

#include <drivers/typed/core/internal.h>
#include <drivers/typed/platform/platform_internal.h>
#include <nuttx/spinlock.h>
#include <nuttx/typed/backend/crc.h>
#include <nuttx/typed/backend/crc_storage.h>
#include <nuttx/typed/backend/display.h>
#include <nuttx/typed/backend/display_storage.h>
#include <nuttx/typed/backend/gfx2d.h>
#include <nuttx/typed/backend/gfx2d_storage.h>
#include <nuttx/typed/backend/gpio.h>
#include <nuttx/typed/backend/gpio_storage.h>
#include <nuttx/typed/backend/rng.h>
#include <nuttx/typed/backend/rng_storage.h>
#include <nuttx/typed/backend/rtc.h>
#include <nuttx/typed/backend/rtc_storage.h>
#include <nuttx/typed/backend/timer.h>
#include <nuttx/typed/backend/timer_storage.h>
#include <nuttx/typed/backend/uart.h>
#include <nuttx/typed/backend/uart_storage.h>
#include <nuttx/typed/dma.h>
#include <nuttx/typed/driver.h>
#include <nuttx/typed/platform.h>
#include <nuttx/typed/provider.h>
#include <nuttx/typed/types.h>

#include <stdalign.h>
#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>

/* =========================================================================
 * Constants & Simulated Physical Memory Arenas
 * =========================================================================
 */

#define FIX_MASTER_ALL   UINT64_C(0xFFFFFFFF)
#define FIX_MASTER_LTDC  10u
#define FIX_MASTER_GFX2D 11u
#define FIX_CACHE_LINE   32u
#define FIX_SDRAM_OFFSET ((uintptr_t)0x10000000u)

static _Alignas(64) uint8_t g_axi_sram[128u * 1024u];
static _Alignas(64) uint8_t g_d2_sram12[64u * 1024u];
static _Alignas(64) uint8_t g_sdram[256u * 1024u];
static _Alignas(64) uint8_t g_flash_ro[4u * 1024u];

static os_memory_window g_mem_windows[4];

static uint32_t g_cache_clean_calls;
static uint32_t g_cache_inv_calls;
static uint32_t g_cache_ci_calls;

static void fix_cache_clean(uintptr_t addr, size_t len)
{
  (void)addr;
  (void)len;
  __atomic_fetch_add(&g_cache_clean_calls, 1u, __ATOMIC_RELAXED);
}

static void fix_cache_invalidate(uintptr_t addr, size_t len)
{
  (void)addr;
  (void)len;
  __atomic_fetch_add(&g_cache_inv_calls, 1u, __ATOMIC_RELAXED);
}

static void fix_cache_clean_invalidate(uintptr_t addr, size_t len)
{
  (void)addr;
  (void)len;
  __atomic_fetch_add(&g_cache_ci_calls, 1u, __ATOMIC_RELAXED);
}

static const os_cache_ops g_fix_cache_ops =
{
  .clean            = fix_cache_clean,
  .invalidate       = fix_cache_invalidate,
  .clean_invalidate = fix_cache_clean_invalidate
};

static uint8_t *fix_bus_to_cpu(uintptr_t bus_addr)
{
  uintptr_t sdram_dma_base = (uintptr_t)g_sdram + FIX_SDRAM_OFFSET;
  if (bus_addr >= sdram_dma_base &&
      bus_addr < sdram_dma_base + sizeof(g_sdram))
    {
      return g_sdram + (bus_addr - sdram_dma_base);
    }

  return (uint8_t *)bus_addr;
}

/* =========================================================================
 * Minimal Standard FDT Builder (0xd00dfeed)
 * =========================================================================
 */

#define FDT_BEGIN_NODE UINT32_C(1)
#define FDT_END_NODE   UINT32_C(2)
#define FDT_PROP       UINT32_C(3)
#define FDT_END        UINT32_C(9)

typedef struct fix_fdt
{
  uint8_t  sblk[16384];
  size_t   slen;
  uint8_t  str[4096];
  size_t   str_len;
  uint32_t crc_sblk_off;
  bool     has_crc;
} fix_fdt;

static void write_be32(uint8_t *p, uint32_t v)
{
  p[0] = (uint8_t)((v >> 24) & 0xFFu);
  p[1] = (uint8_t)((v >> 16) & 0xFFu);
  p[2] = (uint8_t)((v >> 8) & 0xFFu);
  p[3] = (uint8_t)(v & 0xFFu);
}

static void write_be64(uint8_t *p, uint64_t v)
{
  write_be32(p, (uint32_t)(v >> 32));
  write_be32(p + 4u, (uint32_t)(v & UINT32_C(0xFFFFFFFF)));
}

static uint32_t crc32_zeroed_slot(const uint8_t *buf, uint32_t total,
                                  uint32_t crc_off)
{
  static const uint8_t zeros[4] = { 0u, 0u, 0u, 0u };
  uint32_t crc = UINT32_C(0xFFFFFFFF);
  crc = os_typed_crc32_ieee_update(crc, buf, crc_off);
  crc = os_typed_crc32_ieee_update(crc, zeros, 4u);
  crc = os_typed_crc32_ieee_update(crc, buf + crc_off + 4u,
                                   total - crc_off - 4u);
  return crc ^ UINT32_C(0xFFFFFFFF);
}

static void fdt_init(fix_fdt *fb)
{
  memset(fb, 0, sizeof(*fb));
}

static void fdt_word(fix_fdt *fb, uint32_t w)
{
  write_be32(fb->sblk + fb->slen, w);
  fb->slen += 4u;
}

static uint32_t fdt_str_off(fix_fdt *fb, const char *s)
{
  size_t off = 0u;
  size_t nlen = strlen(s) + 1u;

  while (off < fb->str_len)
    {
      const char *cur = (const char *)(fb->str + off);
      size_t clen = strlen(cur) + 1u;
      if (strcmp(cur, s) == 0)
        {
          return (uint32_t)off;
        }
      off += clen;
    }

  memcpy(fb->str + fb->str_len, s, nlen);
  off = fb->str_len;
  fb->str_len += nlen;
  return (uint32_t)off;
}

static void fdt_begin(fix_fdt *fb, const char *name)
{
  size_t nlen = strlen(name) + 1u;
  fdt_word(fb, FDT_BEGIN_NODE);
  memcpy(fb->sblk + fb->slen, name, nlen);
  fb->slen += nlen;
  while ((fb->slen & 3u) != 0u)
    {
      fb->sblk[fb->slen++] = 0u;
    }
}

static void fdt_end(fix_fdt *fb)
{
  fdt_word(fb, FDT_END_NODE);
}

static void fdt_prop_raw(fix_fdt *fb, const char *name,
                         const uint8_t *data, size_t len)
{
  uint32_t soff = fdt_str_off(fb, name);
  fdt_word(fb, FDT_PROP);
  fdt_word(fb, (uint32_t)len);
  fdt_word(fb, soff);
  if (len > 0u)
    {
      memcpy(fb->sblk + fb->slen, data, len);
      fb->slen += len;
      while ((fb->slen & 3u) != 0u)
        {
          fb->sblk[fb->slen++] = 0u;
        }
    }
}

static void fdt_prop_u32(fix_fdt *fb, const char *name, uint32_t v)
{
  uint8_t b[4];
  write_be32(b, v);
  fdt_prop_raw(fb, name, b, 4u);
}

static void fdt_prop_u64(fix_fdt *fb, const char *name, uint64_t v)
{
  uint8_t b[8];
  write_be64(b, v);
  fdt_prop_raw(fb, name, b, 8u);
}

static void fdt_prop_str(fix_fdt *fb, const char *name, const char *s)
{
  fdt_prop_raw(fb, name, (const uint8_t *)s, strlen(s) + 1u);
}

static void fdt_prop_crc_slot(fix_fdt *fb)
{
  fb->crc_sblk_off = (uint32_t)(fb->slen + 12u);
  fb->has_crc = true;
  fdt_prop_u32(fb, "crc32", 0u);
}

static uint32_t fdt_finish(fix_fdt *fb, uint8_t *out, size_t cap)
{
  uint32_t rsv_off = 40u;
  uint32_t struct_off = 56u;
  uint32_t strings_off;
  uint32_t total;

  fdt_word(fb, FDT_END);
  strings_off = struct_off + (uint32_t)fb->slen;
  total = strings_off + (uint32_t)fb->str_len;
  if (total > cap)
    {
      return 0u;
    }

  memset(out, 0, total);
  write_be32(out + 0x00u, OS_DTB_FDT_MAGIC);
  write_be32(out + 0x04u, total);
  write_be32(out + 0x08u, struct_off);
  write_be32(out + 0x0Cu, strings_off);
  write_be32(out + 0x10u, rsv_off);
  write_be32(out + 0x14u, 17u);
  write_be32(out + 0x18u, 16u);
  write_be32(out + 0x1Cu, 0u);
  write_be32(out + 0x20u, (uint32_t)fb->str_len);
  write_be32(out + 0x24u, (uint32_t)fb->slen);
  memcpy(out + struct_off, fb->sblk, fb->slen);
  memcpy(out + strings_off, fb->str, fb->str_len);

  if (fb->has_crc)
    {
      uint32_t crc_off = struct_off + fb->crc_sblk_off;
      write_be32(out + crc_off, crc32_zeroed_slot(out, total, crc_off));
    }

  return total;
}

/* =========================================================================
 * Mock Hardware Backends (GPIO, UART, CRC, RNG, TIMER, RTC, DISPLAY, GFX2D)
 * =========================================================================
 */

/* --- 1. GPIO Backend (up to 4 instances: gpio0, gpio_btn0, gpio_ext0...) --- */

typedef struct fix_gpio_hw
{
  os_gpio_backend base;
  spinlock_t      lock;
  bool            phys_high;
  uint32_t        irq_edge_mask;
  bool            in_use;
} fix_gpio_hw;

static fix_gpio_hw g_gpio_pool[4];
static fix_gpio_hw *g_gpio_btn_hw;

static os_result fix_gpio_read(os_gpio_backend *b, bool *out_high)
{
  fix_gpio_hw *hw = OS_CONTAINER_OF(b, fix_gpio_hw, base);
  irqstate_t flags = spin_lock_irqsave(&hw->lock);
  *out_high = hw->phys_high;
  spin_unlock_irqrestore(&hw->lock, flags);
  return OS_RESULT_OK;
}

static os_result fix_gpio_write(os_gpio_backend *b, bool high)
{
  fix_gpio_hw *hw = OS_CONTAINER_OF(b, fix_gpio_hw, base);
  irqstate_t flags = spin_lock_irqsave(&hw->lock);
  hw->phys_high = high;
  spin_unlock_irqrestore(&hw->lock, flags);
  return OS_RESULT_OK;
}

static os_result fix_gpio_toggle(os_gpio_backend *b)
{
  fix_gpio_hw *hw = OS_CONTAINER_OF(b, fix_gpio_hw, base);
  irqstate_t flags = spin_lock_irqsave(&hw->lock);
  hw->phys_high = !hw->phys_high;
  spin_unlock_irqrestore(&hw->lock, flags);
  return OS_RESULT_OK;
}

static os_result fix_gpio_set_irq_edge(os_gpio_backend *b,
                                       uint32_t phys_edge_mask)
{
  fix_gpio_hw *hw = OS_CONTAINER_OF(b, fix_gpio_hw, base);
  irqstate_t flags = spin_lock_irqsave(&hw->lock);
  hw->irq_edge_mask = phys_edge_mask;
  spin_unlock_irqrestore(&hw->lock, flags);
  return OS_RESULT_OK;
}

static os_result fix_gpio_shutdown(os_gpio_backend *b)
{
  fix_gpio_hw *hw = OS_CONTAINER_OF(b, fix_gpio_hw, base);
  irqstate_t flags = spin_lock_irqsave(&hw->lock);
  hw->irq_edge_mask = OS_GPIO_PHYS_EDGE_NONE;
  spin_unlock_irqrestore(&hw->lock, flags);
  return OS_RESULT_OK;
}

static const os_gpio_backend_ops g_fix_gpio_ops =
{
  .read_phys    = fix_gpio_read,
  .write_phys   = fix_gpio_write,
  .toggle_phys  = fix_gpio_toggle,
  .set_irq_edge = fix_gpio_set_irq_edge,
  .shutdown     = fix_gpio_shutdown
};

static os_result fix_gpio_probe(const os_device_desc *dev, const uint32_t *raw)
{
  uint32_t i;
  (void)raw;

  for (i = 0u; i < 4u; i++)
    {
      if (!g_gpio_pool[i].in_use)
        {
          fix_gpio_hw *hw = &g_gpio_pool[i];
          const os_gpio_family_config_t *fcfg =
            (const os_gpio_family_config_t *)(uintptr_t)dev->family_config;
          memset(hw, 0, sizeof(*hw));
          spin_lock_init(&hw->lock);
          hw->base.ops = &g_fix_gpio_ops;
          if (fcfg != NULL)
            {
              bool logical_high = (fcfg->initial_level == OS_GPIO_ACTIVE);
              hw->phys_high = fcfg->active_low ? !logical_high : logical_high;
            }
          hw->in_use = true;
          if (dev->name != NULL && strcmp(dev->name, "gpio_btn0") == 0)
            {
              g_gpio_btn_hw = hw;
            }
          return os_gpio_register_device(dev, &hw->base);
        }
    }

  return os_typed_res(OS_NO_MEMORY, OS_DOMAIN_GPIO, 0u, 0u);
}

OS_DRIVER(g_fix_gpio_drv, uint32_t, fix_gpio_probe);

/* --- 2. UART Backend --- */

typedef struct fix_uart_hw
{
  os_uart_backend base;
  spinlock_t      lock;
  os_uart_line    line;
  uint8_t         tx_buf[1024];
  uint32_t        tx_len;
  bool            rx_active;
} fix_uart_hw;

static fix_uart_hw g_uart_hw;

static os_result fix_uart_configure(os_uart_backend *b,
                                    const os_uart_line *line,
                                    os_uart_line *actual)
{
  fix_uart_hw *hw = OS_CONTAINER_OF(b, fix_uart_hw, base);
  irqstate_t flags = spin_lock_irqsave(&hw->lock);
  hw->line = *line;
  if (actual != NULL)
    {
      *actual = *line;
    }
  spin_unlock_irqrestore(&hw->lock, flags);
  return OS_RESULT_OK;
}

static os_result fix_uart_tx_poll(os_uart_backend *b,
                                  const uint8_t *buf,
                                  uint32_t len,
                                  os_deadline deadline,
                                  const volatile bool *abort_flag,
                                  uint32_t *out_sent)
{
  fix_uart_hw *hw = OS_CONTAINER_OF(b, fix_uart_hw, base);
  irqstate_t flags;
  uint32_t copy_len;

  (void)deadline;
  if (abort_flag != NULL && __atomic_load_n(abort_flag, __ATOMIC_ACQUIRE))
    {
      if (out_sent != NULL) *out_sent = 0u;
      return os_typed_res(OS_CANCELLED, OS_DOMAIN_UART, 0u, 0u);
    }

  flags = spin_lock_irqsave(&hw->lock);
  copy_len = len;
  if (hw->tx_len + copy_len > sizeof(hw->tx_buf))
    {
      copy_len = (uint32_t)sizeof(hw->tx_buf) - hw->tx_len;
    }
  if (copy_len > 0u)
    {
      memcpy(hw->tx_buf + hw->tx_len, buf, copy_len);
      hw->tx_len += copy_len;
    }
  spin_unlock_irqrestore(&hw->lock, flags);

  if (out_sent != NULL)
    {
      *out_sent = len;
    }
  return OS_RESULT_OK;
}

static os_result fix_uart_rx_start_irq(os_uart_backend *b)
{
  fix_uart_hw *hw = OS_CONTAINER_OF(b, fix_uart_hw, base);
  irqstate_t flags = spin_lock_irqsave(&hw->lock);
  hw->rx_active = true;
  spin_unlock_irqrestore(&hw->lock, flags);
  return OS_RESULT_OK;
}

static os_result fix_uart_rx_stop(os_uart_backend *b)
{
  fix_uart_hw *hw = OS_CONTAINER_OF(b, fix_uart_hw, base);
  irqstate_t flags = spin_lock_irqsave(&hw->lock);
  hw->rx_active = false;
  spin_unlock_irqrestore(&hw->lock, flags);
  return OS_RESULT_OK;
}

static os_result fix_uart_shutdown(os_uart_backend *b)
{
  return fix_uart_rx_stop(b);
}

static const os_uart_backend_ops g_fix_uart_ops =
{
  .configure    = fix_uart_configure,
  .tx_poll      = fix_uart_tx_poll,
  .rx_start_irq = fix_uart_rx_start_irq,
  .rx_stop      = fix_uart_rx_stop,
  .shutdown     = fix_uart_shutdown
};

static os_result fix_uart_probe(const os_device_desc *dev, const uint32_t *raw)
{
  (void)raw;
  memset(&g_uart_hw, 0, sizeof(g_uart_hw));
  spin_lock_init(&g_uart_hw.lock);
  g_uart_hw.base.ops = &g_fix_uart_ops;
  return os_uart_register_device(dev, &g_uart_hw.base);
}

OS_DRIVER(g_fix_uart_drv, uint32_t, fix_uart_probe);

/* --- 3. CRC Backend (Real Bitwise Software CRC Engine) --- */

static os_crc_backend g_crc_hw;

static uint8_t reflect8(uint8_t v)
{
  uint8_t r = 0u;
  int i;
  for (i = 0; i < 8; i++)
    {
      r = (uint8_t)((r << 1u) | ((v >> i) & 1u));
    }
  return r;
}

static os_result fix_crc_accumulate(os_crc_backend *b,
                                    const os_crc_config *cfg,
                                    uint32_t init_state,
                                    const uint8_t *data,
                                    size_t len,
                                    uint32_t *out_state)
{
  uint32_t width = cfg->width_bits;
  uint32_t mask = (width == 32u) ? UINT32_C(0xFFFFFFFF)
                                 : ((UINT32_C(1) << width) - 1u);
  uint32_t top_bit = UINT32_C(1) << (width - 1u);
  uint32_t crc = init_state & mask;
  size_t i;

  (void)b;
  for (i = 0u; i < len; i++)
    {
      uint8_t byte = cfg->reflect_in ? reflect8(data[i]) : data[i];
      uint32_t bit;
      crc ^= ((uint32_t)byte << (width - 8u));
      for (bit = 0u; bit < 8u; bit++)
        {
          if ((crc & top_bit) != 0u)
            {
              crc = ((crc << 1u) ^ cfg->poly) & mask;
            }
          else
            {
              crc = (crc << 1u) & mask;
            }
        }
    }

  *out_state = crc & mask;
  return OS_RESULT_OK;
}

static const os_crc_backend_ops g_fix_crc_ops =
{
  .accumulate = fix_crc_accumulate
};

static os_result fix_crc_probe(const os_device_desc *dev, const uint32_t *raw)
{
  (void)raw;
  memset(&g_crc_hw, 0, sizeof(g_crc_hw));
  g_crc_hw.ops = &g_fix_crc_ops;
  g_crc_hw.info.width_mask =
    OS_CRC_WIDTH_BIT(8) | OS_CRC_WIDTH_BIT(16) | OS_CRC_WIDTH_BIT(32);
  g_crc_hw.info.caps = OS_CRC_CAP_CUSTOM_POLY | OS_CRC_CAP_CUSTOM_INIT |
                       OS_CRC_CAP_REFLECT_IN;
  g_crc_hw.info.default_poly = UINT32_C(0x04C11DB7);
  g_crc_hw.info.default_init = UINT32_C(0xFFFFFFFF);
  g_crc_hw.info.clock_hz = UINT32_C(240000000);
  g_crc_hw.info.slice_bytes = 256u;
  return os_crc_register_device(dev, &g_crc_hw);
}

OS_DRIVER(g_fix_crc_drv, uint32_t, fix_crc_probe);

/* --- 4. RNG Backend (Deterministic xorshift64* PRNG) --- */

typedef struct fix_rng_hw
{
  os_rng_backend base;
  uint64_t       state;
} fix_rng_hw;

static fix_rng_hw g_rng_hw;

static os_result fix_rng_generate(os_rng_backend *b,
                                  uint8_t *buf,
                                  size_t len,
                                  os_deadline deadline,
                                  os_rng_slice_diag *diag)
{
  fix_rng_hw *hw = OS_CONTAINER_OF(b, fix_rng_hw, base);
  size_t i = 0u;

  (void)deadline;
  if (diag != NULL)
    {
      diag->seed_errors = 0u;
      diag->clock_errors = 0u;
    }

  while (i < len)
    {
      uint64_t x = hw->state;
      uint64_t val;
      size_t chunk;

      x ^= x >> 12;
      x ^= x << 25;
      x ^= x >> 27;
      hw->state = x;
      val = x * UINT64_C(0x2545F4914F6CDD1D);

      chunk = (len - i < 8u) ? (len - i) : 8u;
      memcpy(buf + i, &val, chunk);
      i += chunk;
    }

  return OS_RESULT_OK;
}

static const os_rng_backend_ops g_fix_rng_ops =
{
  .generate = fix_rng_generate
};

static os_result fix_rng_probe(const os_device_desc *dev, const uint32_t *raw)
{
  (void)raw;
  memset(&g_rng_hw, 0, sizeof(g_rng_hw));
  g_rng_hw.state = UINT64_C(0x123456789ABCDEF0);
  g_rng_hw.base.ops = &g_fix_rng_ops;
  g_rng_hw.base.info.caps = OS_RNG_CAP_HEALTH_MONITOR;
  g_rng_hw.base.info.clock_hz = UINT32_C(48000000);
  g_rng_hw.base.info.word_bytes = 4u;
  g_rng_hw.base.info.slice_bytes = 64u;
  return os_rng_register_device(dev, &g_rng_hw.base);
}

OS_DRIVER(g_fix_rng_drv, uint32_t, fix_rng_probe);

/* --- 5. TIMER Backend --- */

typedef struct fix_timer_hw
{
  os_timer_backend base;
  spinlock_t       lock;
  bool             running;
  uint64_t         period_ns;
  uint64_t         ticks;
  int64_t          encoder_pos;
} fix_timer_hw;

static fix_timer_hw g_timer_hw;

static os_result fix_timer_open(os_timer_backend *b)
{
  (void)b;
  return OS_RESULT_OK;
}

static os_result fix_timer_close(os_timer_backend *b)
{
  fix_timer_hw *hw = OS_CONTAINER_OF(b, fix_timer_hw, base);
  irqstate_t flags = spin_lock_irqsave(&hw->lock);
  hw->running = false;
  spin_unlock_irqrestore(&hw->lock, flags);
  return OS_RESULT_OK;
}

static os_result fix_timer_start(os_timer_backend *b,
                                 os_timer_mode active_mode,
                                 uint64_t period_ns,
                                 uint64_t *out_actual_period_ns)
{
  fix_timer_hw *hw = OS_CONTAINER_OF(b, fix_timer_hw, base);
  irqstate_t flags = spin_lock_irqsave(&hw->lock);
  (void)active_mode;
  hw->running = true;
  hw->period_ns = period_ns;
  hw->ticks += 100u;
  if (out_actual_period_ns != NULL)
    {
      *out_actual_period_ns = period_ns;
    }
  spin_unlock_irqrestore(&hw->lock, flags);
  return OS_RESULT_OK;
}

static os_result fix_timer_stop(os_timer_backend *b)
{
  fix_timer_hw *hw = OS_CONTAINER_OF(b, fix_timer_hw, base);
  irqstate_t flags = spin_lock_irqsave(&hw->lock);
  hw->running = false;
  spin_unlock_irqrestore(&hw->lock, flags);
  return OS_RESULT_OK;
}

static os_result fix_timer_get_counter(os_timer_backend *b,
                                       uint64_t *out_ticks,
                                       uint64_t *out_ns)
{
  fix_timer_hw *hw = OS_CONTAINER_OF(b, fix_timer_hw, base);
  irqstate_t flags = spin_lock_irqsave(&hw->lock);
  uint64_t t = ++hw->ticks;
  spin_unlock_irqrestore(&hw->lock, flags);
  if (out_ticks != NULL) *out_ticks = t;
  if (out_ns != NULL) *out_ns = t * UINT64_C(1000); /* 1 MHz tick */
  return OS_RESULT_OK;
}

static os_result fix_timer_set_period_ns(os_timer_backend *b,
                                         uint64_t period_ns,
                                         uint64_t *out_actual_period_ns)
{
  fix_timer_hw *hw = OS_CONTAINER_OF(b, fix_timer_hw, base);
  irqstate_t flags = spin_lock_irqsave(&hw->lock);
  hw->period_ns = period_ns;
  if (out_actual_period_ns != NULL)
    {
      *out_actual_period_ns = period_ns;
    }
  spin_unlock_irqrestore(&hw->lock, flags);
  return OS_RESULT_OK;
}

static const os_timer_backend_ops g_fix_timer_ops =
{
  .open          = fix_timer_open,
  .close         = fix_timer_close,
  .start         = fix_timer_start,
  .stop          = fix_timer_stop,
  .get_counter   = fix_timer_get_counter,
  .set_period_ns = fix_timer_set_period_ns
};

static os_result fix_timer_probe(const os_device_desc *dev, const uint32_t *raw)
{
  (void)raw;
  memset(&g_timer_hw, 0, sizeof(g_timer_hw));
  spin_lock_init(&g_timer_hw.lock);
  g_timer_hw.base.ops = &g_fix_timer_ops;
  g_timer_hw.base.info.caps =
    OS_TIMER_CAP_PERIODIC | OS_TIMER_CAP_ONESHOT | OS_TIMER_CAP_WIDTH_32BIT;
  g_timer_hw.base.info.default_mode = OS_TIMER_MODE_PERIODIC;
  g_timer_hw.base.info.timer_clk_hz = UINT32_C(240000000);
  g_timer_hw.base.info.tick_hz = UINT32_C(1000000);
  g_timer_hw.base.info.counter_bits = 32u;
  g_timer_hw.base.info.period_mutable = true;
  return os_timer_register_device(dev, &g_timer_hw.base);
}

OS_DRIVER(g_fix_timer_drv, uint32_t, fix_timer_probe);

/* --- 6. RTC Backend --- */

typedef struct fix_rtc_hw
{
  os_rtc_backend base;
  os_rtc_time    cur_time;
  uint32_t       backup[8];
  int32_t        calib_ppb;
  bool           alarm_armed[2];
} fix_rtc_hw;

static fix_rtc_hw g_rtc_hw;

static os_result fix_rtc_get_time(os_rtc_backend *b, os_rtc_time *out,
                                  os_deadline deadline)
{
  fix_rtc_hw *hw = OS_CONTAINER_OF(b, fix_rtc_hw, base);
  (void)deadline;
  *out = hw->cur_time;
  return OS_RESULT_OK;
}

static os_result fix_rtc_set_time(os_rtc_backend *b, const os_rtc_time *t,
                                  os_deadline deadline)
{
  fix_rtc_hw *hw = OS_CONTAINER_OF(b, fix_rtc_hw, base);
  (void)deadline;
  hw->cur_time = *t;
  return OS_RESULT_OK;
}

static os_result fix_rtc_set_alarm(os_rtc_backend *b, uint8_t alarm_id,
                                   const os_rtc_alarm_config *cfg,
                                   os_deadline deadline,
                                   bool *out_already_due)
{
  fix_rtc_hw *hw = OS_CONTAINER_OF(b, fix_rtc_hw, base);
  (void)cfg;
  (void)deadline;
  if (alarm_id >= 2u)
    {
      return os_typed_res(OS_INVALID_ARGUMENT, OS_DOMAIN_RTC, 0u, 0u);
    }
  hw->alarm_armed[alarm_id] = true;
  if (out_already_due != NULL)
    {
      *out_already_due = false;
    }
  return OS_RESULT_OK;
}

static os_result fix_rtc_cancel_alarm(os_rtc_backend *b, uint8_t alarm_id,
                                      os_deadline deadline)
{
  fix_rtc_hw *hw = OS_CONTAINER_OF(b, fix_rtc_hw, base);
  (void)deadline;
  if (alarm_id >= 2u)
    {
      return os_typed_res(OS_INVALID_ARGUMENT, OS_DOMAIN_RTC, 0u, 0u);
    }
  hw->alarm_armed[alarm_id] = false;
  return OS_RESULT_OK;
}

static os_result fix_rtc_backup_read(os_rtc_backend *b, uint32_t index,
                                     uint32_t *out_value, os_deadline deadline)
{
  fix_rtc_hw *hw = OS_CONTAINER_OF(b, fix_rtc_hw, base);
  (void)deadline;
  if (index >= 8u)
    {
      return os_typed_res(OS_INVALID_ARGUMENT, OS_DOMAIN_RTC, 0u, 0u);
    }
  *out_value = hw->backup[index];
  return OS_RESULT_OK;
}

static os_result fix_rtc_backup_write(os_rtc_backend *b, uint32_t index,
                                      uint32_t value, os_deadline deadline)
{
  fix_rtc_hw *hw = OS_CONTAINER_OF(b, fix_rtc_hw, base);
  (void)deadline;
  if (index >= 8u)
    {
      return os_typed_res(OS_INVALID_ARGUMENT, OS_DOMAIN_RTC, 0u, 0u);
    }
  hw->backup[index] = value;
  return OS_RESULT_OK;
}

static os_result fix_rtc_set_calib(os_rtc_backend *b, int32_t ppb,
                                   os_deadline deadline)
{
  fix_rtc_hw *hw = OS_CONTAINER_OF(b, fix_rtc_hw, base);
  (void)deadline;
  hw->calib_ppb = ppb;
  return OS_RESULT_OK;
}

static os_result fix_rtc_get_calib(os_rtc_backend *b, int32_t *out_ppb,
                                   os_deadline deadline)
{
  fix_rtc_hw *hw = OS_CONTAINER_OF(b, fix_rtc_hw, base);
  (void)deadline;
  *out_ppb = hw->calib_ppb;
  return OS_RESULT_OK;
}

static const os_rtc_backend_ops g_fix_rtc_ops =
{
  .get_time            = fix_rtc_get_time,
  .set_time            = fix_rtc_set_time,
  .set_alarm           = fix_rtc_set_alarm,
  .cancel_alarm        = fix_rtc_cancel_alarm,
  .backup_read         = fix_rtc_backup_read,
  .backup_write        = fix_rtc_backup_write,
  .set_calibration_ppb = fix_rtc_set_calib,
  .get_calibration_ppb = fix_rtc_get_calib
};

static os_result fix_rtc_probe(const os_device_desc *dev, const uint32_t *raw)
{
  (void)raw;
  memset(&g_rtc_hw, 0, sizeof(g_rtc_hw));
  g_rtc_hw.base.ops = &g_fix_rtc_ops;
  g_rtc_hw.base.initial_calendar_valid = true;
  g_rtc_hw.base.info.caps = OS_RTC_CAP_ALARM | OS_RTC_CAP_SUBSECOND |
                            OS_RTC_CAP_BACKUP_REG | OS_RTC_CAP_CALIBRATION;
  g_rtc_hw.base.info.clock_source = OS_RTC_CLK_LSE;
  g_rtc_hw.base.info.clock_hz = 32768u;
  g_rtc_hw.base.info.subsec_res_ns = 3906250u;
  g_rtc_hw.base.info.min_calib_ppb = -487000;
  g_rtc_hw.base.info.max_calib_ppb = 488000;
  g_rtc_hw.base.info.min_year = 2000u;
  g_rtc_hw.base.info.max_year = 2099u;
  g_rtc_hw.base.info.alarm_count = 2u;
  g_rtc_hw.base.info.backup_reg_count = 8u;
  g_rtc_hw.cur_time = (os_rtc_time){
    .year = 2026u, .month = 12u, .day = 16u,
    .hour = 10u, .minute = 0u, .second = 0u,
    .weekday = 3u, .subsec_ns = 0u
  };
  return os_rtc_register_device(dev, &g_rtc_hw.base);
}

OS_DRIVER(g_fix_rtc_drv, uint32_t, fix_rtc_probe);

/* --- 7. DISPLAY Backend (HW_SCANOUT 64x64 2-layer panel) --- */

typedef struct fix_display_hw
{
  os_display_backend base;
  bool               scanning;
  uint32_t           submit_count;
} fix_display_hw;

static fix_display_hw g_display_hw;

static os_result fix_display_start_scanout(os_display_backend *b,
                                           const os_display_layer_hw *layers,
                                           uint32_t layer_count,
                                           uint32_t default_bg_rgb888)
{
  fix_display_hw *hw = OS_CONTAINER_OF(b, fix_display_hw, base);
  (void)layers;
  (void)layer_count;
  (void)default_bg_rgb888;
  hw->scanning = true;
  return OS_RESULT_OK;
}

static os_result fix_display_stop_scanout(os_display_backend *b,
                                          os_deadline deadline)
{
  fix_display_hw *hw = OS_CONTAINER_OF(b, fix_display_hw, base);
  (void)deadline;
  hw->scanning = false;
  return OS_RESULT_OK;
}

static os_result fix_display_submit_layers(os_display_backend *b,
                                           const os_display_layer_hw *layers,
                                           uint32_t layer_count)
{
  fix_display_hw *hw = OS_CONTAINER_OF(b, fix_display_hw, base);
  (void)layers;
  (void)layer_count;
  hw->submit_count++;
  return OS_RESULT_OK;
}

static const os_display_backend_ops g_fix_display_ops =
{
  .start_scanout = fix_display_start_scanout,
  .stop_scanout  = fix_display_stop_scanout,
  .submit_layers = fix_display_submit_layers
};

static os_result fix_display_probe(const os_device_desc *dev,
                                   const uint32_t *raw)
{
  (void)raw;
  memset(&g_display_hw, 0, sizeof(g_display_hw));
  g_display_hw.base.ops = &g_fix_display_ops;
  g_display_hw.base.dma_master_id = FIX_MASTER_LTDC;
  g_display_hw.base.info.width = 64u;
  g_display_hw.base.info.height = 64u;
  g_display_hw.base.info.refresh_mhz = 60000u;
  g_display_hw.base.info.pixel_clock_hz = 10000000u;
  g_display_hw.base.info.default_format = OS_PIXEL_FMT_ARGB8888;
  g_display_hw.base.info.supported_formats =
    OS_PIXEL_FMT_BIT(OS_PIXEL_FMT_ARGB8888) |
    OS_PIXEL_FMT_BIT(OS_PIXEL_FMT_RGB565);
  g_display_hw.base.info.caps =
    OS_DISPLAY_CAP_HW_SCANOUT | OS_DISPLAY_CAP_VSYNC |
    OS_DISPLAY_CAP_OVERLAY;
  g_display_hw.base.info.fb_align_bytes = 32u;
  g_display_hw.base.info.max_layers = 2u;
  return os_display_register_device(dev, &g_display_hw.base);
}

OS_DRIVER(g_fix_display_drv, uint32_t, fix_display_probe);

/* --- 8. GFX2D Backend (Synchronous Software Rasterizer for FILL & BLIT) --- */

static os_gfx2d_backend g_gfx2d_hw;

static os_result fix_gfx2d_start(os_gfx2d_backend *b,
                                 const os_gfx2d_hw_op *op)
{
  uint8_t *dst_base = fix_bus_to_cpu(op->dst_addr);
  uint32_t bpp = os_pixel_format_bpp((os_pixel_format)op->dst_format);
  uint16_t y;
  uint16_t x;

  (void)b;
  if (op->op == OS_GFX2D_OP_FILL)
    {
      for (y = 0u; y < op->height; y++)
        {
          uint8_t *row = dst_base + (size_t)y * op->dst_stride_bytes;
          for (x = 0u; x < op->width; x++)
            {
              if (bpp == 4u)
                {
                  uint32_t px = op->color_argb8888;
                  memcpy(row + (size_t)x * 4u, &px, 4u);
                }
              else if (bpp == 2u)
                {
                  uint16_t r = (uint16_t)(((op->color_argb8888 >> 16) & 0xFFu) >> 3);
                  uint16_t g = (uint16_t)(((op->color_argb8888 >> 8) & 0xFFu) >> 2);
                  uint16_t bl = (uint16_t)((op->color_argb8888 & 0xFFu) >> 3);
                  uint16_t px16 = (uint16_t)((r << 11) | (g << 5) | bl);
                  memcpy(row + (size_t)x * 2u, &px16, 2u);
                }
            }
        }
      return OS_RESULT_OK;
    }

  if (op->op == OS_GFX2D_OP_BLIT && op->fg_format == op->dst_format)
    {
      const uint8_t *src_base = fix_bus_to_cpu(op->fg_addr);
      size_t row_bytes = (size_t)op->width * bpp;
      for (y = 0u; y < op->height; y++)
        {
          memcpy(dst_base + (size_t)y * op->dst_stride_bytes,
                 src_base + (size_t)y * op->fg_stride_bytes,
                 row_bytes);
        }
      return OS_RESULT_OK;
    }

  return OS_RESULT_OK;
}

static os_result fix_gfx2d_abort(os_gfx2d_backend *b)
{
  (void)b;
  return OS_RESULT_OK;
}

static const os_gfx2d_backend_ops g_fix_gfx2d_ops =
{
  .start    = fix_gfx2d_start,
  .abort_hw = fix_gfx2d_abort
};

static os_result fix_gfx2d_probe(const os_device_desc *dev, const uint32_t *raw)
{
  (void)raw;
  memset(&g_gfx2d_hw, 0, sizeof(g_gfx2d_hw));
  g_gfx2d_hw.ops = &g_fix_gfx2d_ops;
  g_gfx2d_hw.dma_master_id = FIX_MASTER_GFX2D;
  g_gfx2d_hw.info.caps = OS_GFX2D_CAP_FILL | OS_GFX2D_CAP_BLIT |
                         OS_GFX2D_CAP_BLEND | OS_GFX2D_CAP_FILL_BLEND;
  g_gfx2d_hw.info.supported_src_formats =
    OS_PIXEL_FMT_BIT(OS_PIXEL_FMT_ARGB8888) |
    OS_PIXEL_FMT_BIT(OS_PIXEL_FMT_RGB565);
  g_gfx2d_hw.info.supported_dst_formats =
    OS_PIXEL_FMT_BIT(OS_PIXEL_FMT_ARGB8888) |
    OS_PIXEL_FMT_BIT(OS_PIXEL_FMT_RGB565);
  g_gfx2d_hw.info.clock_hz = UINT32_C(240000000);
  g_gfx2d_hw.info.max_width = 1024u;
  g_gfx2d_hw.info.max_height = 1024u;
  g_gfx2d_hw.info.surface_align_bytes = 32u;
  g_gfx2d_hw.info.src_align_bytes = 4u;
  g_gfx2d_hw.info.batch_chunk_size = 16u;
  return os_gfx2d_register_device(dev, &g_gfx2d_hw);
}

OS_DRIVER(g_fix_gfx2d_drv, uint32_t, fix_gfx2d_probe);

/* =========================================================================
 * DTB Schema Tables & Platform Boot Descriptor
 * =========================================================================
 */

static const os_dtb_field_desc k_gpio_fam_fields[] =
{
  { "caps", OS_DTB_FIELD_U32, offsetof(os_gpio_family_config_t, caps), 4u, NULL, 0u, 0u, 0u, 0u },
  { "debounce_ms", OS_DTB_FIELD_U32, offsetof(os_gpio_family_config_t, debounce_ms), 4u, NULL, 0u, 0u, 0u, 0u },
  { "initial_direction", OS_DTB_FIELD_U32, offsetof(os_gpio_family_config_t, initial_direction), 4u, NULL, 0u, 0u, 0u, 0u },
  { "initial_drive", OS_DTB_FIELD_U32, offsetof(os_gpio_family_config_t, initial_drive), 4u, NULL, 0u, 0u, 0u, 0u },
  { "initial_pull", OS_DTB_FIELD_U32, offsetof(os_gpio_family_config_t, initial_pull), 4u, NULL, 0u, 0u, 0u, 0u },
  { "initial_level", OS_DTB_FIELD_U32, offsetof(os_gpio_family_config_t, initial_level), 4u, NULL, 0u, 0u, 0u, 0u },
  { "active_low", OS_DTB_FIELD_BOOL, offsetof(os_gpio_family_config_t, active_low), 1u, NULL, 0u, 0u, 0u, 0u }
};

static const os_dtb_field_desc k_uart_line_fields[] =
{
  { "baudrate", OS_DTB_FIELD_U32, offsetof(os_uart_line, baudrate), 4u, NULL, 0u, 0u, 0u, 0u },
  { "data_bits", OS_DTB_FIELD_U8, offsetof(os_uart_line, data_bits), 1u, NULL, 0u, 0u, 0u, 0u },
  { "parity", OS_DTB_FIELD_U8, offsetof(os_uart_line, parity), 1u, NULL, 0u, 0u, 0u, 0u },
  { "stop_half_bits", OS_DTB_FIELD_U8, offsetof(os_uart_line, stop_half_bits), 1u, NULL, 0u, 0u, 0u, 0u }
};

static const os_dtb_field_desc k_uart_dma_fields[] =
{
  { "tx_mode", OS_DTB_FIELD_U8, offsetof(os_family_dma_caps, tx_mode), 1u, NULL, 0u, 0u, 0u, 0u },
  { "rx_mode", OS_DTB_FIELD_U8, offsetof(os_family_dma_caps, rx_mode), 1u, NULL, 0u, 0u, 0u, 0u }
};

static const os_dtb_field_desc k_uart_fam_fields[] =
{
  { "initial_line", OS_DTB_FIELD_STRUCT, offsetof(os_uart_family_config_t, initial_line), sizeof(os_uart_line), k_uart_line_fields, 4u, sizeof(os_uart_line), 0u, 0u },
  { "rx_ring", OS_DTB_FIELD_REF_STORAGE, offsetof(os_uart_family_config_t, rx_ring), sizeof(uint8_t *), NULL, 0u, 0u, 0u, 0u },
  { "rx_ring_bytes", OS_DTB_FIELD_U32, offsetof(os_uart_family_config_t, rx_ring_bytes), 4u, NULL, 0u, 0u, 0u, 0u },
  { "rx_mode", OS_DTB_FIELD_U32, offsetof(os_uart_family_config_t, rx_mode), 4u, NULL, 0u, 0u, 0u, 0u },
  { "delimiter", OS_DTB_FIELD_U32, offsetof(os_uart_family_config_t, delimiter), 4u, NULL, 0u, 0u, 0u, 0u },
  { "max_packet_bytes", OS_DTB_FIELD_U32, offsetof(os_uart_family_config_t, max_packet_bytes), 4u, NULL, 0u, 0u, 0u, 0u },
  { "dma", OS_DTB_FIELD_STRUCT, offsetof(os_uart_family_config_t, dma), sizeof(os_family_dma_caps), k_uart_dma_fields, 2u, sizeof(os_family_dma_caps), 0u, 0u }
};

static const os_dtb_field_desc k_timer_fam_fields[] =
{
  { "initial_period_ns", OS_DTB_FIELD_U64, offsetof(os_timer_family_config_t, initial_period_ns), 8u, NULL, 0u, 0u, 0u, 0u },
  { "mode", OS_DTB_FIELD_U32, offsetof(os_timer_family_config_t, mode), 4u, NULL, 0u, 0u, 0u, 0u },
  { "period_mutable", OS_DTB_FIELD_BOOL, offsetof(os_timer_family_config_t, period_mutable), 1u, NULL, 0u, 0u, 0u, 0u }
};

static const os_dtb_field_desc k_rtc_fam_fields[] =
{
  { "sync_wall_clock", OS_DTB_FIELD_BOOL, offsetof(os_rtc_family_config_t, sync_wall_clock), 1u, NULL, 0u, 0u, 0u, 0u }
};

static const os_dtb_field_desc k_display_fam_fields[] =
{
  { "default_brightness_ppm", OS_DTB_FIELD_U32, offsetof(os_display_family_config_t, default_brightness_ppm), 4u, NULL, 0u, 0u, 0u, 0u },
  { "default_bg_rgb888", OS_DTB_FIELD_U32, offsetof(os_display_family_config_t, default_bg_rgb888), 4u, NULL, 0u, 0u, 0u, 0u }
};

static const os_dtb_field_desc k_u32_flag_fields[] =
{
  { "flags", OS_DTB_FIELD_U32, 0u, 4u, NULL, 0u, 0u, 0u, 0u }
};

static const os_family_entry k_fix_families[] =
{
  {
    .name = "gpio",
    .family = OS_FAMILY_GPIO,
    .family_config_size = sizeof(os_gpio_family_config_t),
    .family_config_align = alignof(os_gpio_family_config_t),
    .family_fields = k_gpio_fam_fields,
    .family_field_count = 7u,
    .flags = 0u,
    .dev_align = alignof(os_gpio_dev),
    .dev_stride = sizeof(os_gpio_dev),
    .reset = os_gpio_family_reset,
    .post_boot = NULL,
    .console_ops = NULL
  },
  {
    .name = "uart",
    .family = OS_FAMILY_UART,
    .family_config_size = sizeof(os_uart_family_config_t),
    .family_config_align = alignof(os_uart_family_config_t),
    .family_fields = k_uart_fam_fields,
    .family_field_count = 7u,
    .flags = OS_FAMILY_FLAG_CONSOLE_CAPABLE,
    .dev_align = alignof(os_uart_dev),
    .dev_stride = sizeof(os_uart_dev),
    .reset = os_uart_family_reset,
    .post_boot = NULL,
    .console_ops = &g_os_uart_console_ops
  },
  {
    .name = "crc",
    .family = OS_FAMILY_CRC,
    .family_config_size = sizeof(os_crc_family_config_t),
    .family_config_align = alignof(os_crc_family_config_t),
    .family_fields = k_u32_flag_fields,
    .family_field_count = 1u,
    .flags = 0u,
    .dev_align = alignof(os_crc_dev),
    .dev_stride = sizeof(os_crc_dev),
    .reset = os_crc_family_reset,
    .post_boot = NULL,
    .console_ops = NULL
  },
  {
    .name = "rng",
    .family = OS_FAMILY_RNG,
    .family_config_size = sizeof(os_rng_family_config_t),
    .family_config_align = alignof(os_rng_family_config_t),
    .family_fields = k_u32_flag_fields,
    .family_field_count = 1u,
    .flags = 0u,
    .dev_align = alignof(os_rng_dev),
    .dev_stride = sizeof(os_rng_dev),
    .reset = os_rng_family_reset,
    .post_boot = NULL,
    .console_ops = NULL
  },
  {
    .name = "timer",
    .family = OS_FAMILY_TIMER,
    .family_config_size = sizeof(os_timer_family_config_t),
    .family_config_align = alignof(os_timer_family_config_t),
    .family_fields = k_timer_fam_fields,
    .family_field_count = 3u,
    .flags = 0u,
    .dev_align = alignof(os_timer_dev),
    .dev_stride = sizeof(os_timer_dev),
    .reset = os_timer_family_reset,
    .post_boot = NULL,
    .console_ops = NULL
  },
  {
    .name = "rtc",
    .family = OS_FAMILY_RTC,
    .family_config_size = sizeof(os_rtc_family_config_t),
    .family_config_align = alignof(os_rtc_family_config_t),
    .family_fields = k_rtc_fam_fields,
    .family_field_count = 1u,
    .flags = 0u,
    .dev_align = alignof(os_rtc_dev),
    .dev_stride = sizeof(os_rtc_dev),
    .reset = os_rtc_family_reset,
    .post_boot = os_rtc_post_boot,
    .console_ops = NULL
  },
  {
    .name = "display",
    .family = OS_FAMILY_DISPLAY,
    .family_config_size = sizeof(os_display_family_config_t),
    .family_config_align = alignof(os_display_family_config_t),
    .family_fields = k_display_fam_fields,
    .family_field_count = 2u,
    .flags = 0u,
    .dev_align = alignof(os_display_dev),
    .dev_stride = sizeof(os_display_dev),
    .reset = os_display_family_reset,
    .post_boot = NULL,
    .console_ops = NULL
  },
  {
    .name = "gfx2d",
    .family = OS_FAMILY_GFX2D,
    .family_config_size = sizeof(os_gfx2d_family_config_t),
    .family_config_align = alignof(os_gfx2d_family_config_t),
    .family_fields = k_u32_flag_fields,
    .family_field_count = 1u,
    .flags = 0u,
    .dev_align = alignof(os_gfx2d_dev),
    .dev_stride = sizeof(os_gfx2d_dev),
    .reset = os_gfx2d_family_reset,
    .post_boot = NULL,
    .console_ops = NULL
  }
};

static const os_driver_entry k_fix_drivers[] =
{
  { "host,gpio",    &g_fix_gpio_drv,    k_u32_flag_fields, 1u, OS_FAMILY_GPIO },
  { "host,uart",    &g_fix_uart_drv,    k_u32_flag_fields, 1u, OS_FAMILY_UART },
  { "host,crc",     &g_fix_crc_drv,     k_u32_flag_fields, 1u, OS_FAMILY_CRC },
  { "host,rng",     &g_fix_rng_drv,     k_u32_flag_fields, 1u, OS_FAMILY_RNG },
  { "host,timer",   &g_fix_timer_drv,   k_u32_flag_fields, 1u, OS_FAMILY_TIMER },
  { "host,rtc",     &g_fix_rtc_drv,     k_u32_flag_fields, 1u, OS_FAMILY_RTC },
  { "host,display", &g_fix_display_drv, k_u32_flag_fields, 1u, OS_FAMILY_DISPLAY },
  { "host,gfx2d",   &g_fix_gfx2d_drv,   k_u32_flag_fields, 1u, OS_FAMILY_GFX2D }
};

static os_alias_entry g_fix_aliases[9];

static const uint8_t k_fix_fingerprint[OS_DTB_FINGERPRINT_BYTES] =
{
  0xA1u, 0xB2u, 0xC3u, 0xD4u, 0xE5u, 0xF6u, 0x07u, 0x18u,
  0x29u, 0x3Au, 0x4Bu, 0x5Cu, 0x6Du, 0x7Eu, 0x8Fu, 0x90u,
  0x11u, 0x22u, 0x33u, 0x44u, 0x55u, 0x66u, 0x77u, 0x88u,
  0x99u, 0xAAu, 0xBBu, 0xCCu, 0xDDu, 0xEEu, 0xFFu, 0x01u
};

static const uint8_t k_fix_clock_hash[OS_DTB_CLOCK_HASH_BYTES] =
{
  0xC0u, 0xC1u, 0xC2u, 0xC3u, 0xC4u, 0xC5u, 0xC6u, 0xC7u,
  0xC8u, 0xC9u, 0xCAu, 0xCBu, 0xCCu, 0xCDu, 0xCEu, 0xCFu,
  0xD0u, 0xD1u, 0xD2u, 0xD3u, 0xD4u, 0xD5u, 0xD6u, 0xD7u,
  0xD8u, 0xD9u, 0xDAu, 0xDBu, 0xDCu, 0xDDu, 0xDEu, 0xDFu
};

static uint8_t  g_default_dtb[8192];
static uint32_t g_default_dtb_size;
static uint8_t  g_valid_overlay_dtb[4096];
static uint32_t g_valid_overlay_size;
static uint8_t  g_bad_overlay_dtb[4096];
static uint32_t g_bad_overlay_size;

static os_platform_boot_desc g_fix_boot_desc;

static void fdt_emit_hw_zero(fix_fdt *fb)
{
  fdt_begin(fb, "hw-config");
  fdt_prop_u32(fb, "flags", 0u);
  fdt_end(fb);
}

static void fdt_emit_empty_resources(fix_fdt *fb)
{
  fdt_begin(fb, "resources");
  fdt_prop_u32(fb, "count", 0u);
  fdt_end(fb);
}

static void build_fixture_dtbs(void)
{
  fix_fdt fb;

  /* 1. Build base default_dtb */
  fdt_init(&fb);
  fdt_begin(&fb, "");
  fdt_prop_u32(&fb, "format-version", OS_DTB_FORMAT_VERSION);
  fdt_prop_crc_slot(&fb);
  fdt_prop_raw(&fb, "firmware-fingerprint", k_fix_fingerprint,
               OS_DTB_FINGERPRINT_BYTES);
  fdt_prop_raw(&fb, "clock-hash", k_fix_clock_hash, OS_DTB_CLOCK_HASH_BYTES);
  fdt_prop_str(&fb, "board", "host-dotnet-sim");
  fdt_prop_str(&fb, "part", "stm32h743xi");
  fdt_prop_str(&fb, "architecture", "arm-cortex-m7");
  fdt_prop_str(&fb, "compatible", "ics,host-dotnet-sim");

  fdt_begin(&fb, "chosen");
  fdt_prop_str(&fb, "console", "uart0");
  fdt_end(&fb);

  fdt_begin(&fb, "aliases");
  fdt_prop_str(&fb, "led0", "gpio0");
  fdt_prop_str(&fb, "btn0", "gpio_btn0");
  fdt_prop_str(&fb, "console", "uart0");
  fdt_prop_str(&fb, "crc0", "crc0");
  fdt_prop_str(&fb, "rng0", "rng0");
  fdt_prop_str(&fb, "tim0", "timer0");
  fdt_prop_str(&fb, "rtc0", "rtc0");
  fdt_prop_str(&fb, "disp0", "display0");
  fdt_prop_str(&fb, "gfx0", "gfx2d0");
  fdt_end(&fb);

  fdt_begin(&fb, "providers");
  fdt_prop_u32(&fb, "count", 0u);
  fdt_end(&fb);

  fdt_begin(&fb, "devices");
  fdt_prop_u32(&fb, "count", 9u);

  /* gpio0: output LED */
  fdt_begin(&fb, "gpio0");
  fdt_prop_u32(&fb, "phandle", 10u);
  fdt_prop_str(&fb, "compatible", "host,gpio");
  fdt_prop_str(&fb, "family", "gpio");
  fdt_prop_u32(&fb, "init-level", OS_INIT_LEVEL_BUS);
  fdt_emit_empty_resources(&fb);
  fdt_begin(&fb, "family-config");
  fdt_prop_u32(&fb, "caps", OS_GPIO_CAP_OUTPUT | OS_GPIO_CAP_INPUT);
  fdt_prop_u32(&fb, "debounce_ms", 0u);
  fdt_prop_u32(&fb, "initial_direction", OS_GPIO_DIR_OUTPUT);
  fdt_prop_u32(&fb, "initial_drive", OS_GPIO_DRIVE_PUSH_PULL);
  fdt_prop_u32(&fb, "initial_pull", OS_GPIO_PULL_NONE);
  fdt_prop_u32(&fb, "initial_level", OS_GPIO_INACTIVE);
  fdt_prop_u32(&fb, "active_low", 0u);
  fdt_end(&fb);
  fdt_emit_hw_zero(&fb);
  fdt_end(&fb);

  /* gpio_btn0: input button with rising/falling edge IRQ */
  fdt_begin(&fb, "gpio_btn0");
  fdt_prop_u32(&fb, "phandle", 11u);
  fdt_prop_str(&fb, "compatible", "host,gpio");
  fdt_prop_str(&fb, "family", "gpio");
  fdt_prop_u32(&fb, "init-level", OS_INIT_LEVEL_BUS);
  fdt_emit_empty_resources(&fb);
  fdt_begin(&fb, "family-config");
  fdt_prop_u32(&fb, "caps", OS_GPIO_CAP_INPUT | OS_GPIO_CAP_IRQ);
  fdt_prop_u32(&fb, "debounce_ms", 0u);
  fdt_prop_u32(&fb, "initial_direction", OS_GPIO_DIR_INPUT);
  fdt_prop_u32(&fb, "initial_drive", OS_GPIO_DRIVE_PUSH_PULL);
  fdt_prop_u32(&fb, "initial_pull", OS_GPIO_PULL_UP);
  fdt_prop_u32(&fb, "initial_level", OS_GPIO_INACTIVE);
  fdt_prop_u32(&fb, "active_low", 0u);
  fdt_end(&fb);
  fdt_emit_hw_zero(&fb);
  fdt_end(&fb);

  /* uart0: console UART */
  fdt_begin(&fb, "uart0");
  fdt_prop_u32(&fb, "phandle", 12u);
  fdt_prop_str(&fb, "compatible", "host,uart");
  fdt_prop_str(&fb, "family", "uart");
  fdt_prop_u32(&fb, "init-level", OS_INIT_LEVEL_BUS);
  fdt_emit_empty_resources(&fb);
  fdt_begin(&fb, "family-config");
  fdt_begin(&fb, "initial_line");
  fdt_prop_u32(&fb, "baudrate", 115200u);
  fdt_prop_u32(&fb, "data_bits", 8u);
  fdt_prop_u32(&fb, "parity", OS_UART_PARITY_NONE);
  fdt_prop_u32(&fb, "stop_half_bits", 2u);
  fdt_end(&fb);
  fdt_begin(&fb, "rx_ring");
  fdt_prop_str(&fb, "storage-name", "uart0_rx_ring");
  fdt_prop_u32(&fb, "bytes", 256u);
  fdt_prop_u32(&fb, "align", 32u);
  fdt_prop_str(&fb, "memory-domain", "AXI_SRAM");
  fdt_end(&fb);
  fdt_prop_u32(&fb, "rx_ring_bytes", 256u);
  fdt_prop_u32(&fb, "rx_mode", OS_UART_RX_RAW);
  fdt_prop_u32(&fb, "delimiter", OS_UART_DELIMITER_NONE);
  fdt_prop_u32(&fb, "max_packet_bytes", 0u);
  fdt_begin(&fb, "dma");
  fdt_prop_u32(&fb, "tx_mode", OS_TRANSPORT_POLL);
  fdt_prop_u32(&fb, "rx_mode", OS_TRANSPORT_IRQ);
  fdt_end(&fb);
  fdt_end(&fb);
  fdt_emit_hw_zero(&fb);
  fdt_end(&fb);

  /* crc0 */
  fdt_begin(&fb, "crc0");
  fdt_prop_u32(&fb, "phandle", 13u);
  fdt_prop_str(&fb, "compatible", "host,crc");
  fdt_prop_str(&fb, "family", "crc");
  fdt_prop_u32(&fb, "init-level", OS_INIT_LEVEL_BUS);
  fdt_emit_empty_resources(&fb);
  fdt_begin(&fb, "family-config");
  fdt_prop_u32(&fb, "flags", 0u);
  fdt_end(&fb);
  fdt_emit_hw_zero(&fb);
  fdt_end(&fb);

  /* rng0 */
  fdt_begin(&fb, "rng0");
  fdt_prop_u32(&fb, "phandle", 14u);
  fdt_prop_str(&fb, "compatible", "host,rng");
  fdt_prop_str(&fb, "family", "rng");
  fdt_prop_u32(&fb, "init-level", OS_INIT_LEVEL_BUS);
  fdt_emit_empty_resources(&fb);
  fdt_begin(&fb, "family-config");
  fdt_prop_u32(&fb, "flags", 0u);
  fdt_end(&fb);
  fdt_emit_hw_zero(&fb);
  fdt_end(&fb);

  /* timer0 */
  fdt_begin(&fb, "timer0");
  fdt_prop_u32(&fb, "phandle", 15u);
  fdt_prop_str(&fb, "compatible", "host,timer");
  fdt_prop_str(&fb, "family", "timer");
  fdt_prop_u32(&fb, "init-level", OS_INIT_LEVEL_BUS);
  fdt_emit_empty_resources(&fb);
  fdt_begin(&fb, "family-config");
  fdt_prop_u64(&fb, "initial_period_ns", UINT64_C(1000000));
  fdt_prop_u32(&fb, "mode", OS_TIMER_MODE_PERIODIC);
  fdt_prop_u32(&fb, "period_mutable", 1u);
  fdt_end(&fb);
  fdt_emit_hw_zero(&fb);
  fdt_end(&fb);

  /* rtc0 */
  fdt_begin(&fb, "rtc0");
  fdt_prop_u32(&fb, "phandle", 16u);
  fdt_prop_str(&fb, "compatible", "host,rtc");
  fdt_prop_str(&fb, "family", "rtc");
  fdt_prop_u32(&fb, "init-level", OS_INIT_LEVEL_BUS);
  fdt_emit_empty_resources(&fb);
  fdt_begin(&fb, "family-config");
  fdt_prop_u32(&fb, "sync_wall_clock", 0u);
  fdt_end(&fb);
  fdt_emit_hw_zero(&fb);
  fdt_end(&fb);

  /* display0 */
  fdt_begin(&fb, "display0");
  fdt_prop_u32(&fb, "phandle", 17u);
  fdt_prop_str(&fb, "compatible", "host,display");
  fdt_prop_str(&fb, "family", "display");
  fdt_prop_u32(&fb, "init-level", OS_INIT_LEVEL_BUS);
  fdt_emit_empty_resources(&fb);
  fdt_begin(&fb, "family-config");
  fdt_prop_u32(&fb, "default_brightness_ppm", 500000u);
  fdt_prop_u32(&fb, "default_bg_rgb888", 0x00102030u);
  fdt_end(&fb);
  fdt_emit_hw_zero(&fb);
  fdt_end(&fb);

  /* gfx2d0 */
  fdt_begin(&fb, "gfx2d0");
  fdt_prop_u32(&fb, "phandle", 18u);
  fdt_prop_str(&fb, "compatible", "host,gfx2d");
  fdt_prop_str(&fb, "family", "gfx2d");
  fdt_prop_u32(&fb, "init-level", OS_INIT_LEVEL_BUS);
  fdt_emit_empty_resources(&fb);
  fdt_begin(&fb, "family-config");
  fdt_prop_u32(&fb, "flags", 0u);
  fdt_end(&fb);
  fdt_emit_hw_zero(&fb);
  fdt_end(&fb);

  fdt_end(&fb); /* devices */
  fdt_end(&fb); /* root */
  g_default_dtb_size = fdt_finish(&fb, g_default_dtb, sizeof(g_default_dtb));

  /* 2. Build valid overlay DTB adding gpio_ext0 */
  fdt_init(&fb);
  fdt_begin(&fb, "");
  fdt_prop_u32(&fb, "format-version", OS_DTB_FORMAT_VERSION);
  fdt_prop_crc_slot(&fb);
  fdt_prop_u32(&fb, "is-overlay", 1u);
  fdt_prop_raw(&fb, "clock-hash", k_fix_clock_hash, OS_DTB_CLOCK_HASH_BYTES);
  fdt_prop_str(&fb, "board", "host-dotnet-sim");
  fdt_prop_str(&fb, "part", "stm32h743xi");
  fdt_prop_str(&fb, "architecture", "arm-cortex-m7");
  fdt_prop_str(&fb, "compatible", "ics,user-overlay");

  fdt_begin(&fb, "providers");
  fdt_prop_u32(&fb, "count", 0u);
  fdt_end(&fb);

  fdt_begin(&fb, "devices");
  fdt_prop_u32(&fb, "count", 1u);
  fdt_begin(&fb, "gpio_ext0");
  fdt_prop_u32(&fb, "phandle", 100u);
  fdt_prop_str(&fb, "compatible", "host,gpio");
  fdt_prop_str(&fb, "family", "gpio");
  fdt_prop_u32(&fb, "init-level", OS_INIT_LEVEL_BUS);
  fdt_emit_empty_resources(&fb);
  fdt_begin(&fb, "family-config");
  fdt_prop_u32(&fb, "caps", OS_GPIO_CAP_OUTPUT | OS_GPIO_CAP_INPUT);
  fdt_prop_u32(&fb, "debounce_ms", 0u);
  fdt_prop_u32(&fb, "initial_direction", OS_GPIO_DIR_OUTPUT);
  fdt_prop_u32(&fb, "initial_drive", OS_GPIO_DRIVE_PUSH_PULL);
  fdt_prop_u32(&fb, "initial_pull", OS_GPIO_PULL_NONE);
  fdt_prop_u32(&fb, "initial_level", OS_GPIO_ACTIVE);
  fdt_prop_u32(&fb, "active_low", 0u);
  fdt_end(&fb);
  fdt_emit_hw_zero(&fb);
  fdt_end(&fb);
  fdt_end(&fb); /* devices */

  fdt_begin(&fb, "aliases");
  fdt_end(&fb);

  fdt_end(&fb); /* root */
  g_valid_overlay_size = fdt_finish(&fb, g_valid_overlay_dtb,
                                    sizeof(g_valid_overlay_dtb));

  /* 3. Build corrupted overlay DTB (corrupt a payload byte after CRC32) */
  memcpy(g_bad_overlay_dtb, g_valid_overlay_dtb, g_valid_overlay_size);
  g_bad_overlay_size = g_valid_overlay_size;
  if (g_bad_overlay_size > 64u)
    {
      g_bad_overlay_dtb[g_bad_overlay_size - 8u] ^= 0xFFu;
    }
}

/* =========================================================================
 * Exported Host Test Fixture Control & Event Injection APIs
 * =========================================================================
 */

OS_DOTNET_ABI_EXPORT os_result os_dotnet_test_fixture_init(void)
{
  static os_dma_heap_desc init_heaps[3];
  os_memory_topology topo;
  os_result res;
  uint32_t i;

  os_platform_reset();
  os_dma_reset();

  memset(g_gpio_pool, 0, sizeof(g_gpio_pool));
  g_gpio_btn_hw = NULL;
  __atomic_store_n(&g_cache_clean_calls, 0u, __ATOMIC_RELAXED);
  __atomic_store_n(&g_cache_inv_calls, 0u, __ATOMIC_RELAXED);
  __atomic_store_n(&g_cache_ci_calls, 0u, __ATOMIC_RELAXED);

  for (i = 0u; i < sizeof(g_flash_ro); i++)
    {
      g_flash_ro[i] = (uint8_t)(i & 0xFFu);
    }

  /* 4 physical memory windows */
  g_mem_windows[0] = (os_memory_window){
    .name             = "AXI_SRAM",
    .cpu_base         = (uintptr_t)g_axi_sram,
    .dma_base         = (uintptr_t)g_axi_sram,
    .size             = sizeof(g_axi_sram),
    .master_mask      = FIX_MASTER_ALL,
    .access           = OS_MEMORY_ACCESS_RW,
    .cache_policy     = OS_CACHE_POLICY_WRITE_BACK,
    .cache_line_bytes = FIX_CACHE_LINE
  };
  g_mem_windows[1] = (os_memory_window){
    .name             = "D2_SRAM12",
    .cpu_base         = (uintptr_t)g_d2_sram12,
    .dma_base         = (uintptr_t)g_d2_sram12,
    .size             = sizeof(g_d2_sram12),
    .master_mask      = FIX_MASTER_ALL,
    .access           = OS_MEMORY_ACCESS_RW,
    .cache_policy     = OS_CACHE_POLICY_WRITE_BACK,
    .cache_line_bytes = FIX_CACHE_LINE
  };
  g_mem_windows[2] = (os_memory_window){
    .name             = "SDRAM",
    .cpu_base         = (uintptr_t)g_sdram,
    .dma_base         = (uintptr_t)g_sdram + FIX_SDRAM_OFFSET,
    .size             = sizeof(g_sdram),
    .master_mask      = FIX_MASTER_ALL,
    .access           = OS_MEMORY_ACCESS_RW,
    .cache_policy     = OS_CACHE_POLICY_WRITE_BACK,
    .cache_line_bytes = FIX_CACHE_LINE
  };
  g_mem_windows[3] = (os_memory_window){
    .name             = "FLASH_RO",
    .cpu_base         = (uintptr_t)g_flash_ro,
    .dma_base         = (uintptr_t)g_flash_ro,
    .size             = sizeof(g_flash_ro),
    .master_mask      = FIX_MASTER_ALL,
    .access           = OS_MEMORY_ACCESS_READ,
    .cache_policy     = OS_CACHE_POLICY_NONE,
    .cache_line_bytes = FIX_CACHE_LINE
  };

  /* Initial DMA heaps: AXI_SRAM (128KB), D2_SRAM12 shard 0 (32KB),
   * D2_SRAM12_1 shard 1 (32KB). SDRAM intentionally has NO initial heap
   * so C# tests can exercise MemoryManager.RegisterHeap / UnregisterHeap.
   */
  init_heaps[0] = (os_dma_heap_desc){
    .name         = "AXI_SRAM",
    .cpu_base     = (uintptr_t)g_axi_sram,
    .dma_base     = (uintptr_t)g_axi_sram,
    .size         = sizeof(g_axi_sram),
    .master_mask  = FIX_MASTER_ALL,
    .preference   = OS_DMA_HEAP_ONCHIP_FAST,
    .use_krn_heap = false
  };
  init_heaps[1] = (os_dma_heap_desc){
    .name         = "D2_SRAM12",
    .cpu_base     = (uintptr_t)g_d2_sram12,
    .dma_base     = (uintptr_t)g_d2_sram12,
    .size         = 32u * 1024u,
    .master_mask  = FIX_MASTER_ALL,
    .preference   = OS_DMA_HEAP_ONCHIP_DEDICATED,
    .use_krn_heap = false
  };
  init_heaps[2] = (os_dma_heap_desc){
    .name         = "D2_SRAM12_1",
    .cpu_base     = (uintptr_t)g_d2_sram12 + 32u * 1024u,
    .dma_base     = (uintptr_t)g_d2_sram12 + 32u * 1024u,
    .size         = 32u * 1024u,
    .master_mask  = FIX_MASTER_ALL,
    .preference   = OS_DMA_HEAP_ONCHIP_DEDICATED,
    .use_krn_heap = false
  };

  memset(&topo, 0, sizeof(topo));
  topo.windows      = g_mem_windows;
  topo.window_count = 4u;
  topo.cache_ops    = &g_fix_cache_ops;
  topo.heaps        = init_heaps;
  topo.heap_count   = 3u;

  res = os_dma_set_memory_topology(&topo);
  if (res.code != OS_OK)
    {
      return res;
    }

  build_fixture_dtbs();

  g_fix_aliases[0] = (os_alias_entry){ "led0",    OS_FAMILY_GPIO,    false, NULL, NULL };
  g_fix_aliases[1] = (os_alias_entry){ "btn0",    OS_FAMILY_GPIO,    false, NULL, NULL };
  g_fix_aliases[2] = (os_alias_entry){ "console", OS_FAMILY_UART,    false, NULL, NULL };
  g_fix_aliases[3] = (os_alias_entry){ "crc0",    OS_FAMILY_CRC,     false, NULL, NULL };
  g_fix_aliases[4] = (os_alias_entry){ "rng0",    OS_FAMILY_RNG,     false, NULL, NULL };
  g_fix_aliases[5] = (os_alias_entry){ "tim0",    OS_FAMILY_TIMER,   false, NULL, NULL };
  g_fix_aliases[6] = (os_alias_entry){ "rtc0",    OS_FAMILY_RTC,     false, NULL, NULL };
  g_fix_aliases[7] = (os_alias_entry){ "disp0",   OS_FAMILY_DISPLAY, false, NULL, NULL };
  g_fix_aliases[8] = (os_alias_entry){ "gfx0",    OS_FAMILY_GFX2D,   false, NULL, NULL };

  memset(&g_fix_boot_desc, 0, sizeof(g_fix_boot_desc));
  g_fix_boot_desc.drivers             = k_fix_drivers;
  g_fix_boot_desc.driver_count        = (uint32_t)(sizeof(k_fix_drivers) / sizeof(k_fix_drivers[0]));
  g_fix_boot_desc.providers           = NULL;
  g_fix_boot_desc.provider_count      = 0u;
  g_fix_boot_desc.families            = k_fix_families;
  g_fix_boot_desc.family_count        = (uint32_t)(sizeof(k_fix_families) / sizeof(k_fix_families[0]));
  g_fix_boot_desc.memory_windows      = g_mem_windows;
  g_fix_boot_desc.memory_window_count = 4u;
  g_fix_boot_desc.aliases             = g_fix_aliases;
  g_fix_boot_desc.alias_count         = 9u;
  g_fix_boot_desc.system_clock_hz     = UINT64_C(480000000);
  g_fix_boot_desc.default_dtb         = g_default_dtb;
  g_fix_boot_desc.default_dtb_size    = g_default_dtb_size;
  memcpy(g_fix_boot_desc.expected_fingerprint, k_fix_fingerprint,
         OS_DTB_FINGERPRINT_BYTES);

  return os_platform_boot(g_default_dtb, g_default_dtb_size, &g_fix_boot_desc);
}

OS_DOTNET_ABI_EXPORT void os_dotnet_test_get_valid_overlay_dtb(
  const uint8_t **out_blob,
  uint32_t *out_size)
{
  if (out_blob != NULL) *out_blob = g_valid_overlay_dtb;
  if (out_size != NULL) *out_size = g_valid_overlay_size;
}

OS_DOTNET_ABI_EXPORT void os_dotnet_test_get_bad_overlay_dtb(
  const uint8_t **out_blob,
  uint32_t *out_size)
{
  if (out_blob != NULL) *out_blob = g_bad_overlay_dtb;
  if (out_size != NULL) *out_size = g_bad_overlay_size;
}

OS_DOTNET_ABI_EXPORT void os_dotnet_test_sdram_region(
  uintptr_t *out_cpu_base,
  uintptr_t *out_dma_base,
  uint32_t *out_size)
{
  if (out_cpu_base != NULL) *out_cpu_base = (uintptr_t)g_sdram;
  if (out_dma_base != NULL) *out_dma_base = (uintptr_t)g_sdram + FIX_SDRAM_OFFSET;
  if (out_size != NULL) *out_size = (uint32_t)sizeof(g_sdram);
}

OS_DOTNET_ABI_EXPORT void os_dotnet_test_ro_region(
  uintptr_t *out_cpu_base,
  uint32_t *out_size)
{
  if (out_cpu_base != NULL) *out_cpu_base = (uintptr_t)g_flash_ro;
  if (out_size != NULL) *out_size = (uint32_t)sizeof(g_flash_ro);
}

OS_DOTNET_ABI_EXPORT void os_dotnet_test_cache_stats(
  uint32_t *out_clean,
  uint32_t *out_inv,
  uint32_t *out_ci)
{
  if (out_clean != NULL)
    {
      *out_clean = __atomic_load_n(&g_cache_clean_calls, __ATOMIC_RELAXED);
    }
  if (out_inv != NULL)
    {
      *out_inv = __atomic_load_n(&g_cache_inv_calls, __ATOMIC_RELAXED);
    }
  if (out_ci != NULL)
    {
      *out_ci = __atomic_load_n(&g_cache_ci_calls, __ATOMIC_RELAXED);
    }
}

OS_DOTNET_ABI_EXPORT void os_dotnet_test_uart_inject_rx(
  const uint8_t *data,
  uint32_t len)
{
  os_uart_port *port = __atomic_load_n(&g_uart_hw.base.owner, __ATOMIC_ACQUIRE);
  if (port != NULL && data != NULL && len > 0u)
    {
      os_uart_backend_rx_push(port, data, len, 0u);
    }
}

OS_DOTNET_ABI_EXPORT uint32_t os_dotnet_test_uart_take_tx(
  uint8_t *out_buf,
  uint32_t cap)
{
  irqstate_t flags = spin_lock_irqsave(&g_uart_hw.lock);
  uint32_t n = g_uart_hw.tx_len < cap ? g_uart_hw.tx_len : cap;
  if (out_buf != NULL && n > 0u)
    {
      memcpy(out_buf, g_uart_hw.tx_buf, n);
    }
  g_uart_hw.tx_len = 0u;
  spin_unlock_irqrestore(&g_uart_hw.lock, flags);
  return n;
}

OS_DOTNET_ABI_EXPORT void os_dotnet_test_gpio_btn_edge(
  uint32_t rising)
{
  if (g_gpio_btn_hw != NULL)
    {
      os_gpio_dev *line = __atomic_load_n(&g_gpio_btn_hw->base.owner,
                                          __ATOMIC_ACQUIRE);
      if (line != NULL)
        {
          bool high = rising != 0u;
          irqstate_t flags = spin_lock_irqsave(&g_gpio_btn_hw->lock);
          g_gpio_btn_hw->phys_high = high;
          spin_unlock_irqrestore(&g_gpio_btn_hw->lock, flags);
          os_gpio_backend_irq_event(line,
                                    high ? OS_GPIO_PHYS_EDGE_RISING
                                         : OS_GPIO_PHYS_EDGE_FALLING,
                                    high);
        }
    }
}

OS_DOTNET_ABI_EXPORT void os_dotnet_test_timer_fire_expire(uint32_t oneshot_stop)
{
  os_timer_hw_notify_expire(&g_timer_hw.base, oneshot_stop != 0u);
}

OS_DOTNET_ABI_EXPORT void os_dotnet_test_rtc_fire_alarm(uint8_t alarm_id)
{
  os_rtc_backend_on_alarm(&g_rtc_hw.base, alarm_id);
}

OS_DOTNET_ABI_EXPORT void os_dotnet_test_display_fire_vsync(void)
{
  os_display_backend_on_vsync(&g_display_hw.base);
}

OS_DOTNET_ABI_EXPORT void os_dotnet_test_display_fire_reload_done(void)
{
  os_display_backend_on_reload_done(&g_display_hw.base);
}
