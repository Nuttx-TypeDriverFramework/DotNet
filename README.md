# NuttX Typed Driver SDK for C# (.NET NativeAOT)

English | [简体中文](README.zh-CN.md)

`DotNet.typed-sdk` is an out-of-tree NuttX service module providing a clean, zero-overhead, NativeAOT-ready C# SDK (`NuttX.Typed`) over the NuttX Typed Driver Framework:

- **26 Typed Peripheral Wrappers**: `Gpio`, `Uart`, `Spi`, `I2c`, `Can`, `Pwm`, `Adc`, `AdcStream`, `Dac`, `Timer`, `Rtc`, `Wdt`, `Crc`, `Rng`, `Mtd`, `Block` (+ `BlockAutomount`), `Eth`, `Display`, `Gfx2d`, `Jpeg`, `Input`, `Usb`, `UsbSerial`, `UsbBulk`, `UsbMsc`, `UsbNet`.
- **Runtime Device Tree (`DeviceTree`)**: board metadata, device/alias/memory-window queries, default DTB inspection, and one-shot runtime overlay (`ApplyOverlay`).
- **Multi-Domain Memory (`MemoryManager` / `NativeBuffer` / `OsSurface`)**: allocate DMA-safe, cache-line-isolated buffers from a named heap, a physical `/memory-windows` region, or by policy/DMA master; dynamic heap registration/unregistration; scoped CPU surface mapping.
- **ISR-Safe Multiplexing (`OsWaitset`)**: wait on multiple peripherals + software signals + `CancellationToken` with zero managed ISR re-entry.

## Quick Setup

1. **Firmware module**: add `"DotNet.typed-sdk"` to your board/product `module.icsmod` `depends` and enable `DOTNET_TYPED_SDK` in CSConfig (compiles the stateless C ABI bridge `typed-sdk/native/abi_bridge.c`).
2. **C# NativeAOT app**: reference `typed-sdk/dotnet/NuttX.Typed.csproj`:
   ```xml
   <ProjectReference Include="path/to/modules/DotNet/typed-sdk/dotnet/NuttX.Typed.csproj" />
   ```

> All 26 device classes support `Open(path)`, `OpenAlias(alias)`, `Open(DeviceDescriptor)`, and zero-exception `Try*` overloads.

---

## Core Platform Examples

### Device Tree (`DeviceTree`)

```csharp
using NuttX.Typed;

Console.WriteLine($"{DeviceTree.BoardName} @ {DeviceTree.SystemClockHz} Hz");
foreach (DeviceDescriptor dev in DeviceTree.GetDevices())
    Console.WriteLine($"  {dev.Name} ({dev.Family}) = {dev.State}");

if (DeviceTree.IsValid(overlayBytes))
    DeviceTree.ApplyOverlay(overlayBytes);
```

### Memory Allocation (`MemoryManager` & `NativeBuffer`)

```csharp
using NuttX.Typed;

// From a named heap
using NativeBuffer heapBuf = MemoryManager.AllocateFromHeap("D2_SRAM12", 4096, alignment: 32);
heapBuf.AsSpan().Fill(0x5A);
heapBuf.CleanCache();

// From a physical /memory-windows region (auto-fallback across split shards)
using NativeBuffer winBuf = MemoryManager.AllocateInWindow("SDRAM", 64 * 1024);

// By policy (Fast on-chip vs Large external bulk)
using NativeBuffer largeBuf = MemoryManager.Allocate(16 * 1024, MemoryAllocPolicy.Large);

// Dynamically register a runtime heap (e.g., remaining SDRAM)
MemoryManager.RegisterHeap("sdram_heap", baseAddr, sizeBytes, MemoryHeapTier.ExternalBulk);
```

### Event Multiplexing (`OsWaitset`)

```csharp
using NuttX.Typed;

using UartDevice uart = UartDevice.OpenAlias("console");
using OsWaitset ws = new();
using WaitsetBinding uartEvt = ws.Bind(uart, UartEventMask.RxReady, userKey: 1);

Span<WaitsetEvent> events = stackalloc WaitsetEvent[8];
int count = ws.Wait(events, OsDeadline.AfterMilliseconds(500), cancellationToken);
for (int i = 0; i < count; i++)
    if (events[i].UserKey == 1) { /* drain UART RX in thread context */ }
```

---

## Peripheral Examples (All 26 Families)

### Basic I/O & Buses (9)

#### GPIO (`GpioDevice`)
```csharp
using GpioDevice led = GpioDevice.OpenAlias("led0");
led.Write(GpioLevel.High);
led.Toggle();
GpioLevel level = led.Read();
```

#### UART (`UartDevice`)
```csharp
using UartDevice uart = UartDevice.OpenAlias("console");
uart.Send("Hello\r\n"u8, OsDeadline.AfterMilliseconds(500));
Span<byte> rx = stackalloc byte[64];
UartRxInfo info = uart.Read(rx, OsDeadline.AfterMilliseconds(200));
```

#### SPI (`SpiDevice`)
```csharp
var cfg = new SpiSlaveConfig(csId: 0, maxHz: 10_000_000, SpiMode.Mode0);
using SpiDevice spi = SpiDevice.OpenAlias("spi1", in cfg);
Span<byte> rx = stackalloc byte[4];
spi.Transfer([0x9F, 0x00, 0x00, 0x00], rx);
```

#### I2C (`I2cDevice`)
```csharp
var cfg = new I2cSlaveConfig(address: 0x50);
using I2cDevice i2c = I2cDevice.OpenAlias("i2c1", in cfg);
Span<byte> data = stackalloc byte[16];
i2c.WriteRead([0x00], data);
```

#### CAN / FDCAN (`CanDevice`)
```csharp
using CanDevice can = CanDevice.OpenAlias("can0");
can.Send(CanFrame.Create(id: 0x123, [0x11, 0x22, 0x33, 0x44]));
CanFrame frame = can.Read(OsDeadline.AfterMilliseconds(100));
```

#### PWM (`PwmDevice`)
```csharp
using PwmDevice pwm = PwmDevice.OpenAlias("pwm0");
pwm.SetPeriodDuty(periodNs: 1_000_000, dutyPpm: 500_000); // 1 kHz, 50%
pwm.Start();
```

#### ADC (`AdcDevice`)
```csharp
using AdcDevice adc = AdcDevice.OpenAlias("adc0");
adc.Calibrate();
int microvolts = adc.ReadMicrovolts();
```

#### ADC Stream (`AdcStreamDevice`)
```csharp
using AdcStreamDevice stream = AdcStreamDevice.OpenAlias("adc_stream0");
Span<ushort> samples = stackalloc ushort[128];
AdcStreamRxInfo info = stream.Read(samples, OsDeadline.AfterMilliseconds(100));
```

#### DAC (`DacDevice`)
```csharp
using DacDevice dac = DacDevice.OpenAlias("dac0");
dac.Calibrate();
dac.WriteMillivolts(channel: 0, millivolts: 1650);
```

### Timers, System, Storage & Network (8)

#### Timer (`TimerDevice`)
```csharp
using TimerDevice timer = TimerDevice.OpenAlias("tim0");
timer.StartPeriodic(periodNs: 10_000_000); // 10 ms
TimerEvent ev = timer.Wait(OsDeadline.AfterMilliseconds(50));
```

#### RTC (`RtcDevice`)
```csharp
using RtcDevice rtc = RtcDevice.OpenAlias("rtc0");
rtc.SetTime(RtcTime.FromDateTime(DateTime.UtcNow));
RtcTime now = rtc.GetTime();
```

#### Watchdog (`WdtDevice`)
```csharp
using WdtDevice wdt = WdtDevice.OpenAlias("wdt0");
wdt.Start(timeoutUs: 2_000_000); // 2 s
wdt.Feed();
```

#### CRC (`CrcDevice`)
```csharp
using CrcDevice crc = CrcDevice.OpenAlias("crc0");
uint sum = crc.Compute(CrcPreset.Crc32Ieee, "123456789"u8); // 0xCBF43926
```

#### RNG (`RngDevice`)
```csharp
using RngDevice rng = RngDevice.OpenAlias("rng0");
uint random = rng.ReadUInt32();
Span<byte> key = stackalloc byte[32];
rng.Fill(key);
```

#### MTD Flash (`MtdDevice`)
```csharp
using MtdDevice flash = MtdDevice.OpenAlias("nor0");
Span<byte> buf = stackalloc byte[256];
flash.Read(offset: 0, buf);

using MtdXipView xip = flash.EnterXip();
ReadOnlySpan<byte> mapped = xip.AsReadOnlySpan(0, 64);
```

#### Block Storage & Automount (`BlockDevice` & `BlockAutomount`)
```csharp
using BlockDevice sd = BlockDevice.OpenAlias("sd0");
byte[] sector = new byte[512];
sd.Read(startLba: 0, sector);

BlockAutomount.StartAlias("sd0");
BlockAutomountInfo mount = BlockAutomount.GetInfoAlias("sd0");
```

#### Ethernet (`EthDevice`)
```csharp
using EthDevice eth = EthDevice.OpenAlias("eth0");
EthInfo info = eth.GetInfo();
Console.WriteLine($"{info.InterfaceName} MAC={info.Mac}");
ushort phyStatus = eth.ReadPhy(register: 0x01);
```

### Graphics, Media, Input & USB (9)

#### Display (`DisplayDevice`)
```csharp
using DisplayDevice display = DisplayDevice.OpenAlias("display0");
using OsSurface fb = display.AllocateFramebuffer();
using (SurfaceCpuMap map = fb.MapCpu())
    map.AsSpan().Clear();
display.Present(fb);
```

#### 2D Graphics (`Gfx2dDevice`)
```csharp
using Gfx2dDevice gfx = Gfx2dDevice.OpenAlias("gfx2d0");
using OsSurface surf = gfx.AllocateSurface(new OsSurfaceSpec(128, 128, PixelFormat.Argb8888));
gfx.Fill(surf, new OsRect(0, 0, 128, 128), colorArgb8888: 0xFF00AAFF);
```

#### JPEG Codec (`JpegDevice`)
```csharp
using JpegDevice jpeg = JpegDevice.OpenAlias("jpeg0");
JpegImageInfo img = jpeg.Probe(jpegBytes);
using OsSurface dst = jpeg.AllocateSurface(new OsSurfaceSpec(img.Width, img.Height, PixelFormat.Rgb565));
jpeg.Decode(jpegBytes, dst);
```

#### Input / Touch (`InputDevice`)
```csharp
using InputDevice touch = InputDevice.OpenAlias("touch0");
InputTouchSnapshot snap = touch.GetTouchState();
foreach (InputTouchPoint pt in snap.ActivePoints)
    Console.WriteLine($"id={pt.Id} ({pt.X}, {pt.Y})");
```

#### USB Device Controller (`UsbDevice`)
```csharp
using UsbDevice usb = UsbDevice.OpenAlias("usb0");
usb.SetSerialString("ICS-0001");
usb.Connect();
UsbDeviceStateInfo state = UsbDevice.GetStateAlias("usb0");
```

#### USB Serial / CDC-ACM (`UsbSerialDevice`)
```csharp
using UsbSerialDevice ser = UsbSerialDevice.OpenAlias("usb_serial0");
ser.Write("ping\r\n"u8);
Span<byte> rx = stackalloc byte[64];
int n = ser.Read(rx, OsDeadline.AfterMilliseconds(200));
```

#### USB Bulk (`UsbBulkDevice`)
```csharp
using UsbBulkDevice bulk = UsbBulkDevice.OpenAlias("usb_bulk0");
bulk.SendPacket([0x01, 0x02, 0x03, 0x04]);
Span<byte> pkt = stackalloc byte[512];
int n = bulk.ReceivePacket(pkt, OsDeadline.AfterMilliseconds(200));
```

#### USB Mass Storage (`UsbMscDevice`)
```csharp
using UsbMscDevice msc = UsbMscDevice.OpenAlias("usb_msc0");
msc.AttachMediaAlias("sd0", readOnly: false);
msc.StartService();
```

#### USB Network / NCM (`UsbNetDevice`)
```csharp
using UsbNetDevice net = UsbNetDevice.OpenAlias("usb_net0");
UsbNetInfo info = net.GetInfo();
Console.WriteLine($"{info.InterfaceName} MAC={info.Mac} LinkUp={net.GetState().LinkUp}");
```

---

## Build & Host Tests

Run from the workspace root (artifacts stay under `build/` to keep `modules/` clean):

```powershell
# 1. Build the host C shared library (real nuttx/drivers/typed/ + abi_bridge.c)
cmake -S modules/DotNet/typed-sdk/tests/native_host_lib -B build/dotnet-sdk-host -G Ninja -DCMAKE_C_COMPILER=clang
cmake --build build/dotnet-sdk-host

# 2. Build the production C# SDK (NativeAOT / Trim analyzers enabled)
dotnet build modules/DotNet/typed-sdk/dotnet/NuttX.Typed.csproj -c Release --artifacts-path build/dotnet-sdk

# 3. Build & run ABI parity + end-to-end integration tests
dotnet build modules/DotNet/typed-sdk/tests/NuttX.Typed.Tests/NuttX.Typed.Tests.csproj -c Release --artifacts-path build/dotnet-sdk
$env:PATH = "$PWD\build\dotnet-sdk-host;$env:PATH"
dotnet build/dotnet-sdk/bin/NuttX.Typed.Tests/release/NuttX.Typed.Tests.dll
```

For full architecture & concurrency invariants, see [typed-sdk/DESIGN.md](typed-sdk/DESIGN.md).
