# NuttX Typed Driver SDK for C# (.NET NativeAOT)

English | [简体中文](README.zh-CN.md)

`DotNet.typed-sdk` is an out-of-tree NuttX service module providing a clean, zero-overhead, NativeAOT-ready C# SDK (`NuttX.Typed`) over the NuttX Typed Driver Framework:

- **26 Typed Peripheral Wrappers**: `Gpio`, `Uart`, `Spi`, `I2c`, `Can`, `Pwm`, `Adc`, `AdcStream`, `Dac`, `Timer`, `Rtc`, `Wdt`, `Crc`, `Rng`, `Mtd`, `Block` (+ `BlockAutomount`), `Eth`, `Display`, `Gfx2d`, `Jpeg`, `Input`, `Usb`, `UsbSerial`, `UsbBulk`, `UsbMsc`, `UsbNet`.
- **Runtime Device Tree (`DeviceTree`)**: board metadata, device/alias/memory-window queries, default DTB inspection, and one-shot runtime overlay (`ApplyOverlay`).
- **Multi-Domain Memory (`MemoryManager` / `NativeBuffer` / `OsSurface`)**: allocate DMA-safe, cache-line-isolated buffers from a named heap, a physical `/memory-windows` region, or by policy/DMA master; dynamic heap registration/unregistration; scoped CPU surface mapping.
- **ISR-Safe Multiplexing (`OsWaitset`)**: wait on multiple peripherals + software signals + `CancellationToken` with zero managed ISR re-entry.

## Quick Setup

1. **Firmware module**: add `"DotNet.typed-sdk"` to your board/product `module.json` `depends` and enable `DOTNET_TYPED_SDK` in CSConfig (compiles the stateless C ABI bridge `typed-sdk/native/abi_bridge.c`).
2. **C# NativeAOT app**: reference `typed-sdk/dotnet/NuttX.Typed.csproj`:
   ```xml
   <ProjectReference Include="path/to/modules/DotNet/typed-sdk/dotnet/NuttX.Typed.csproj" />
   ```

## Examples

### 1. Peripherals (GPIO & UART)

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

### 2. Device Tree (`DeviceTree`)

```csharp
using NuttX.Typed;

Console.WriteLine($"{DeviceTree.BoardName} @ {DeviceTree.SystemClockHz} Hz");

foreach (DeviceDescriptor dev in DeviceTree.GetDevices())
{
    Console.WriteLine($"  {dev.Name} ({dev.Family}) = {dev.State}");
}

// Validate & apply a one-shot runtime overlay DTB
if (DeviceTree.IsValid(overlayBytes))
{
    DeviceTree.ApplyOverlay(overlayBytes);
}
```

### 3. Memory Allocation (`MemoryManager` & `NativeBuffer`)

```csharp
using NuttX.Typed;

// Allocate from a named heap
using NativeBuffer heapBuf = MemoryManager.AllocateFromHeap("D2_SRAM12", 4096, alignment: 32);
heapBuf.AsSpan().Fill(0x5A);
heapBuf.CleanCache();

// Allocate from a physical /memory-windows region (auto-fallback across split shards)
using NativeBuffer winBuf = MemoryManager.AllocateInWindow("SDRAM", 64 * 1024);

// Allocate by policy (Fast on-chip vs Large external bulk)
using NativeBuffer largeBuf = MemoryManager.Allocate(16 * 1024, MemoryAllocPolicy.Large);

// Dynamically register/unregister a runtime heap (e.g., remaining SDRAM)
MemoryManager.RegisterHeap("sdram_heap", baseAddr, sizeBytes, MemoryHeapTier.ExternalBulk);
```

### 4. Display & Surface (`DisplayDevice` & `OsSurface`)

```csharp
using NuttX.Typed;

using DisplayDevice display = DisplayDevice.OpenAlias("display0");
using OsSurface fb = display.AllocateFramebuffer();

using (SurfaceCpuMap map = fb.MapCpu())
{
    map.AsSpan().Clear();
} // Automatically unmapped & cache-synced here

display.Present(fb);
```

### 5. Event Multiplexing (`OsWaitset`)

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
        // Drain UART RX in managed thread context
    }
}
```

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
