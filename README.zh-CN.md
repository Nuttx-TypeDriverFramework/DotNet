# NuttX 强类型驱动框架 C# SDK（.NET NativeAOT）

[English](README.md) | 简体中文

`DotNet.typed-sdk` 是面向 NuttX 强类型驱动框架的树外服务模块，为客户 C# NativeAOT 应用提供零开销、强类型、可直接上手的 `NuttX.Typed` 类库：

- **26 个外设族友好封装**：`Gpio`、`Uart`、`Spi`、`I2c`、`Can`、`Pwm`、`Adc`、`AdcStream`、`Dac`、`Timer`、`Rtc`、`Wdt`、`Crc`、`Rng`、`Mtd`、`Block`（含 `BlockAutomount`）、`Eth`、`Display`、`Gfx2d`、`Jpeg`、`Input`、`Usb`、`UsbSerial`、`UsbBulk`、`UsbMsc`、`UsbNet`。
- **运行期设备树（`DeviceTree`）**：查询板名/主频、设备表、别名表、内存窗口、只读默认 DTB 字节流，以及一次性运行期增量叠加（`ApplyOverlay`）。
- **多域内存申请（`MemoryManager` / `NativeBuffer` / `OsSurface`）**：支持按命名堆、按 `/memory-windows` 物理窗口或按策略/DMA Master 申请缓存行隔离内存，支持运行期动态挂/卸堆与作用域自动解映射图形缓冲。
- **ISR 安全多路复用（`OsWaitset`）**：同时等待多个外设事件、软件信号与 `CancellationToken`，零托管 ISR 回调重入。

## 快速接入

1. **固件侧**：在板级/产品 `module.json` 的 `depends` 中加入 `"DotNet.typed-sdk"`，并在 CSConfig 中启用 `DOTNET_TYPED_SDK`（自动编译无状态 C 桥 `typed-sdk/native/abi_bridge.c`）。
2. **C# NativeAOT 应用侧**：直接引用 `typed-sdk/dotnet/NuttX.Typed.csproj`：
   ```xml
   <ProjectReference Include="path/to/modules/DotNet/typed-sdk/dotnet/NuttX.Typed.csproj" />
   ```

## 使用示例

### 1. 外设访问（GPIO 与 UART）

```csharp
using NuttX.Typed;

// GPIO
using GpioDevice led = GpioDevice.OpenAlias("led0");
led.Write(GpioLevel.High);
led.Toggle();

// UART
using UartDevice uart = UartDevice.OpenAlias("console");
uart.Send("Hello from C# NativeAOT!\r\n"u8, OsDeadline.AfterMilliseconds(500));

Span<byte> rx = stackalloc byte[64];
if (uart.TryRead(rx, OsDeadline.AfterMilliseconds(200), out UartRxInfo info).IsOk)
{
    ReadOnlySpan<byte> received = rx[..(int)info.BytesRead];
}
```

### 2. 设备树 DTB（`DeviceTree`）

```csharp
using NuttX.Typed;

Console.WriteLine($"{DeviceTree.BoardName} @ {DeviceTree.SystemClockHz} Hz");

foreach (DeviceDescriptor dev in DeviceTree.GetDevices())
{
    Console.WriteLine($"  {dev.Name} ({dev.Family}) = {dev.State}");
}

// 校验并应用运行期一次性增量 Overlay DTB
if (DeviceTree.IsValid(overlayBytes))
{
    DeviceTree.ApplyOverlay(overlayBytes);
}
```

### 3. 从指定内存域/堆申请内存（`MemoryManager` 与 `NativeBuffer`）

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

### 4. 显示与图形缓冲（`DisplayDevice` 与 `OsSurface`）

```csharp
using NuttX.Typed;

using DisplayDevice display = DisplayDevice.OpenAlias("display0");
using OsSurface fb = display.AllocateFramebuffer();

using (SurfaceCpuMap map = fb.MapCpu())
{
    map.AsSpan().Clear();
} // 离开作用域自动 unmap_cpu 并维护 Cache

display.Present(fb);
```

### 5. 事件多路复用（`OsWaitset`）

```csharp
using NuttX.Typed;

using UartDevice uart = UartDevice.OpenAlias("console");
using OsWaitset ws = new();
using WaitsetBinding uartEvt = ws.Bind(uart, UartEventMask.RxReady, userKey: 1);

Span<WaitsetEvent> events = stackalloc WaitsetEvent[8];
int count = ws.Wait(events, OsDeadline.AfterMilliseconds(500), cancellationToken);
for (int i = 0; i < count; i++)
{
    if (events[i].UserKey == 1)
    {
        // 在托管线程上下文中读取 UART 数据
    }
}
```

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
