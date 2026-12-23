# NuttX 强类型驱动框架 C# SDK（.NET NativeAOT）

[English](README.md) | 简体中文

`DotNet.typed-sdk` 是面向 NuttX 强类型驱动框架的树外服务模块，为客户 C# NativeAOT 应用提供零开销、强类型、可直接上手的 `NuttX.Typed` 类库：

- **26 个外设族友好封装**：`Gpio`、`Uart`、`Spi`、`I2c`、`Can`、`Pwm`、`Adc`、`AdcStream`、`Dac`、`Timer`、`Rtc`、`Wdt`、`Crc`、`Rng`、`Mtd`、`Block`（含 `BlockAutomount`）、`Eth`、`Display`、`Gfx2d`、`Jpeg`、`Input`、`Usb`、`UsbSerial`、`UsbBulk`、`UsbMsc`、`UsbNet`。
- **运行期设备树（`DeviceTree`）**：查询板名/主频、设备表、别名表、内存窗口、只读默认 DTB 字节流，以及一次性运行期增量叠加（`ApplyOverlay`）。
- **多域内存申请（`MemoryManager` / `NativeBuffer` / `OsSurface`）**：支持按命名堆、按 `/memory-windows` 物理窗口或按策略/DMA Master 申请缓存行隔离内存，支持运行期动态挂/卸堆与作用域自动解映射图形缓冲。
- **ISR 安全多路复用（`OsWaitset`）**：同时等待多个外设事件、软件信号与 `CancellationToken`，零托管 ISR 回调重入。

## 快速接入

1. **固件侧**：在板级/产品 `module.icsmod` 的 `depends` 中加入 `"DotNet.typed-sdk"`，并在 CSConfig 中启用 `DOTNET_TYPED_SDK`（自动编译无状态 C 桥 `typed-sdk/native/abi_bridge.c`）。
2. **C# NativeAOT 应用侧**：直接引用 `typed-sdk/dotnet/NuttX.Typed.csproj`：
   ```xml
   <ProjectReference Include="path/to/modules/DotNet/typed-sdk/dotnet/NuttX.Typed.csproj" />
   ```

> 全部 26 个外设类均统一支持 `Open(path)`、`OpenAlias(alias)`、`Open(DeviceDescriptor)` 以及零异常热路径 `Try*` 重载。

---

## 核心平台示例

### 设备树 DTB（`DeviceTree`）

```csharp
using NuttX.Typed;

Console.WriteLine($"{DeviceTree.BoardName} @ {DeviceTree.SystemClockHz} Hz");
foreach (DeviceDescriptor dev in DeviceTree.GetDevices())
    Console.WriteLine($"  {dev.Name} ({dev.Family}) = {dev.State}");

if (DeviceTree.IsValid(overlayBytes))
    DeviceTree.ApplyOverlay(overlayBytes);
```

### 从指定内存域/堆申请内存（`MemoryManager` 与 `NativeBuffer`）

```csharp
using NuttX.Typed;

// 按命名堆申请
using NativeBuffer heapBuf = MemoryManager.AllocateFromHeap("D2_SRAM12", 4096, alignment: 32);
heapBuf.AsSpan().Fill(0x5A);
heapBuf.CleanCache();

// 按物理 /memory-windows 窗口名申请（多分片自动回退）
using NativeBuffer winBuf = MemoryManager.AllocateInWindow("SDRAM", 64 * 1024);

// 按策略申请（Fast 片上高速 / Large 片外大容量）
using NativeBuffer largeBuf = MemoryManager.Allocate(16 * 1024, MemoryAllocPolicy.Large);

// 运行期动态挂堆（如移交剩余片外 SDRAM 给 OS）
MemoryManager.RegisterHeap("sdram_heap", baseAddr, sizeBytes, MemoryHeapTier.ExternalBulk);
```

### 事件多路复用（`OsWaitset`）

```csharp
using NuttX.Typed;

using UartDevice uart = UartDevice.OpenAlias("console");
using OsWaitset ws = new();
using WaitsetBinding uartEvt = ws.Bind(uart, UartEventMask.RxReady, userKey: 1);

Span<WaitsetEvent> events = stackalloc WaitsetEvent[8];
int count = ws.Wait(events, OsDeadline.AfterMilliseconds(500), cancellationToken);
for (int i = 0; i < count; i++)
    if (events[i].UserKey == 1) { /* 在托管线程中读取 UART 数据 */ }
```

---

## 全部 26 个外设族示例

### 基础 I/O 与总线（9 族）

#### GPIO（`GpioDevice`）
```csharp
using GpioDevice led = GpioDevice.OpenAlias("led0");
led.Write(GpioLevel.High);
led.Toggle();
GpioLevel level = led.Read();
```

#### UART（`UartDevice`）
```csharp
using UartDevice uart = UartDevice.OpenAlias("console");
uart.Send("Hello\r\n"u8, OsDeadline.AfterMilliseconds(500));
Span<byte> rx = stackalloc byte[64];
UartRxInfo info = uart.Read(rx, OsDeadline.AfterMilliseconds(200));
```

#### SPI（`SpiDevice`）
```csharp
var cfg = new SpiSlaveConfig(csId: 0, maxHz: 10_000_000, SpiMode.Mode0);
using SpiDevice spi = SpiDevice.OpenAlias("spi1", in cfg);
Span<byte> rx = stackalloc byte[4];
spi.Transfer([0x9F, 0x00, 0x00, 0x00], rx);
```

#### I2C（`I2cDevice`）
```csharp
var cfg = new I2cSlaveConfig(address: 0x50);
using I2cDevice i2c = I2cDevice.OpenAlias("i2c1", in cfg);
Span<byte> data = stackalloc byte[16];
i2c.WriteRead([0x00], data);
```

#### CAN / FDCAN（`CanDevice`）
```csharp
using CanDevice can = CanDevice.OpenAlias("can0");
can.Send(CanFrame.Create(id: 0x123, [0x11, 0x22, 0x33, 0x44]));
CanFrame frame = can.Read(OsDeadline.AfterMilliseconds(100));
```

#### PWM（`PwmDevice`）
```csharp
using PwmDevice pwm = PwmDevice.OpenAlias("pwm0");
pwm.SetPeriodDuty(periodNs: 1_000_000, dutyPpm: 500_000); // 1 kHz, 50%
pwm.Start();
```

#### ADC（`AdcDevice`）
```csharp
using AdcDevice adc = AdcDevice.OpenAlias("adc0");
adc.Calibrate();
int microvolts = adc.ReadMicrovolts();
```

#### ADC 连续采样流（`AdcStreamDevice`）
```csharp
using AdcStreamDevice stream = AdcStreamDevice.OpenAlias("adc_stream0");
Span<ushort> samples = stackalloc ushort[128];
AdcStreamRxInfo info = stream.Read(samples, OsDeadline.AfterMilliseconds(100));
```

#### DAC（`DacDevice`）
```csharp
using DacDevice dac = DacDevice.OpenAlias("dac0");
dac.Calibrate();
dac.WriteMillivolts(channel: 0, millivolts: 1650);
```

### 定时、系统、存储与网络（8 族）

#### 定时器（`TimerDevice`）
```csharp
using TimerDevice timer = TimerDevice.OpenAlias("tim0");
timer.StartPeriodic(periodNs: 10_000_000); // 10 ms
TimerEvent ev = timer.Wait(OsDeadline.AfterMilliseconds(50));
```

#### 实时时钟（`RtcDevice`）
```csharp
using RtcDevice rtc = RtcDevice.OpenAlias("rtc0");
rtc.SetTime(RtcTime.FromDateTime(DateTime.UtcNow));
RtcTime now = rtc.GetTime();
```

#### 看门狗（`WdtDevice`）
```csharp
using WdtDevice wdt = WdtDevice.OpenAlias("wdt0");
wdt.Start(timeoutUs: 2_000_000); // 2 s
wdt.Feed();
```

#### 硬件 CRC（`CrcDevice`）
```csharp
using CrcDevice crc = CrcDevice.OpenAlias("crc0");
uint sum = crc.Compute(CrcPreset.Crc32Ieee, "123456789"u8); // 0xCBF43926
```

#### 硬件随机数（`RngDevice`）
```csharp
using RngDevice rng = RngDevice.OpenAlias("rng0");
uint random = rng.ReadUInt32();
Span<byte> key = stackalloc byte[32];
rng.Fill(key);
```

#### MTD Flash（`MtdDevice`）
```csharp
using MtdDevice flash = MtdDevice.OpenAlias("nor0");
Span<byte> buf = stackalloc byte[256];
flash.Read(offset: 0, buf);

using MtdXipView xip = flash.EnterXip();
ReadOnlySpan<byte> mapped = xip.AsReadOnlySpan(0, 64);
```

#### 块存储与自动挂载（`BlockDevice` 与 `BlockAutomount`）
```csharp
using BlockDevice sd = BlockDevice.OpenAlias("sd0");
byte[] sector = new byte[512];
sd.Read(startLba: 0, sector);

BlockAutomount.StartAlias("sd0");
BlockAutomountInfo mount = BlockAutomount.GetInfoAlias("sd0");
```

#### 以太网（`EthDevice`）
```csharp
using EthDevice eth = EthDevice.OpenAlias("eth0");
EthInfo info = eth.GetInfo();
Console.WriteLine($"{info.InterfaceName} MAC={info.Mac}");
ushort phyStatus = eth.ReadPhy(register: 0x01);
```

### 图形、多媒体、输入与 USB（9 族）

#### 显示控制器（`DisplayDevice`）
```csharp
using DisplayDevice display = DisplayDevice.OpenAlias("display0");
using OsSurface fb = display.AllocateFramebuffer();
using (SurfaceCpuMap map = fb.MapCpu())
    map.AsSpan().Clear();
display.Present(fb);
```

#### 2D 图形加速（`Gfx2dDevice`）
```csharp
using Gfx2dDevice gfx = Gfx2dDevice.OpenAlias("gfx2d0");
using OsSurface surf = gfx.AllocateSurface(new OsSurfaceSpec(128, 128, PixelFormat.Argb8888));
gfx.Fill(surf, new OsRect(0, 0, 128, 128), colorArgb8888: 0xFF00AAFF);
```

#### 硬件 JPEG 编解码（`JpegDevice`）
```csharp
using JpegDevice jpeg = JpegDevice.OpenAlias("jpeg0");
JpegImageInfo img = jpeg.Probe(jpegBytes);
using OsSurface dst = jpeg.AllocateSurface(new OsSurfaceSpec(img.Width, img.Height, PixelFormat.Rgb565));
jpeg.Decode(jpegBytes, dst);
```

#### 输入/触摸屏（`InputDevice`）
```csharp
using InputDevice touch = InputDevice.OpenAlias("touch0");
InputTouchSnapshot snap = touch.GetTouchState();
foreach (InputTouchPoint pt in snap.ActivePoints)
    Console.WriteLine($"id={pt.Id} ({pt.X}, {pt.Y})");
```

#### USB 设备控制器（`UsbDevice`）
```csharp
using UsbDevice usb = UsbDevice.OpenAlias("usb0");
usb.SetSerialString("ICS-0001");
usb.Connect();
UsbDeviceStateInfo state = UsbDevice.GetStateAlias("usb0");
```

#### USB 虚拟串口 / CDC-ACM（`UsbSerialDevice`）
```csharp
using UsbSerialDevice ser = UsbSerialDevice.OpenAlias("usb_serial0");
ser.Write("ping\r\n"u8);
Span<byte> rx = stackalloc byte[64];
int n = ser.Read(rx, OsDeadline.AfterMilliseconds(200));
```

#### USB Bulk 传输（`UsbBulkDevice`）
```csharp
using UsbBulkDevice bulk = UsbBulkDevice.OpenAlias("usb_bulk0");
bulk.SendPacket([0x01, 0x02, 0x03, 0x04]);
Span<byte> pkt = stackalloc byte[512];
int n = bulk.ReceivePacket(pkt, OsDeadline.AfterMilliseconds(200));
```

#### USB 大容量存储 / MSC（`UsbMscDevice`）
```csharp
using UsbMscDevice msc = UsbMscDevice.OpenAlias("usb_msc0");
msc.AttachMediaAlias("sd0", readOnly: false);
msc.StartService();
```

#### USB 网络 / NCM（`UsbNetDevice`）
```csharp
using UsbNetDevice net = UsbNetDevice.OpenAlias("usb_net0");
UsbNetInfo info = net.GetInfo();
Console.WriteLine($"{info.InterfaceName} MAC={info.Mac} LinkUp={net.GetState().LinkUp}");
```

---

## 构建与 Host 集成测试

在工作区根目录执行（产物统一输出到 `build/`，不污染 `modules/` 源码树）：

```powershell
# 1. 编译 Host 真 C 驱动框架动态库（nuttx/drivers/typed/ + abi_bridge.c）
cmake -S modules/DotNet/typed-sdk/tests/native_host_lib -B build/dotnet-sdk-host -G Ninja -DCMAKE_C_COMPILER=clang
cmake --build build/dotnet-sdk-host

# 2. 编译生产 C# SDK（开启 NativeAOT / Trim 分析器）
dotnet build modules/DotNet/typed-sdk/dotnet/NuttX.Typed.csproj -c Release --artifacts-path build/dotnet-sdk

# 3. 编译并运行 ABI 对账与端到端集成测试
dotnet build modules/DotNet/typed-sdk/tests/NuttX.Typed.Tests/NuttX.Typed.Tests.csproj -c Release --artifacts-path build/dotnet-sdk
$env:PATH = "$PWD\build\dotnet-sdk-host;$env:PATH"
dotnet build/dotnet-sdk/bin/NuttX.Typed.Tests/release/NuttX.Typed.Tests.dll
```

完整架构设计与并发/生命周期不变量参见 [typed-sdk/DESIGN.md](typed-sdk/DESIGN.md)。
