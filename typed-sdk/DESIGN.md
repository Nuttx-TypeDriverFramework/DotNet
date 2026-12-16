# `DotNet.typed-sdk` — C# NativeAOT Typed Driver SDK Architecture Blueprint

## 1. Purpose & Module Positioning

`modules/DotNet/typed-sdk` is an out-of-tree `service` module in package `DotNet` (`modules/DotNet/csconfig-package.json`, `version: 1.0.0`). It provides an idiomatic, NativeAOT-ready, zero-overhead C# SDK over the NuttX Typed Driver Framework without modifying any file under `nuttx/`.

Core customer capabilities:
1. **Typed Peripheral Wrappers**: Safe, ergonomic `IDisposable` C# classes covering all 26 typed peripheral families (`GPIO`, `UART`, `SPI`, `I2C`, `CAN`, `PWM`, `ADC`, `ADC_STREAM`, `DAC`, `TIMER`, `RTC`, `WDT`, `CRC`, `RNG`, `MTD`, `BLOCK`, `ETH`, `DISPLAY`, `GFX2D`, `JPEG`, `INPUT`, `USB_DEV`, `USB_SERIAL`, `USB_BULK`, `USB_MSC`, `USB_NET`).
2. **Device Tree (DTB) Runtime API**: Runtime DTB validation, one-shot additive runtime overlay (`os_platform_apply_dtb`), overlay/boot error diagnostics, board/clock/boot-flag metadata, device/alias/memory-window enumeration, path/alias resolution, and read-only access to the embedded default DTB bytes.
3. **Multi-Domain Memory Allocation & Topology API**: Direct allocation from a named heap (`AllocateFromHeap`), a physical `/memory-windows` domain (`AllocateInWindow`), or by DMA master & policy (`Allocate`), backed by `NativeBuffer` (`IDisposable`, `Span<byte>`/`Span<T>`, Cache sync, automatic `os_dma_free`), plus runtime heap registration/unregistration (supporting Path B SDRAM partitioning), memory topology queries, and `OsSurface` scoped CPU mapping.
4. **ISR-Safe Event Multiplexing (`OsWaitset`)**: Bridge to `os_waitset` and all 17 event-producing peripheral families without ever invoking managed delegates from hardware ISRs.

## 2. Package & Directory Layout

```text
modules/DotNet/
├── csconfig-package.json            # id: "DotNet", kind: "modules", version: "1.0.0"
└── typed-sdk/
    ├── module.json                  # id: "DotNet.typed-sdk", kind: "service"
    ├── CSConfig.cs                  # CONFIG_DOTNET_TYPED_SDK (under TYPED_DRIVER_FRAMEWORK)
    ├── CMakeLists.txt               # 3-line nuttx_add_driver(SOURCES native/abi_bridge.c)
    ├── native/
    │   ├── include/dotnet_typed_sdk/abi_bridge.h
    │   └── abi_bridge.c             # Stateless C11 thin export bridge (zero global pools, zero nuttx/ edits)
    ├── dotnet/
    │   ├── NuttX.Typed.csproj       # net10.0, IsAotCompatible, IsTrimmable, DisableRuntimeMarshalling
    │   ├── Interop/                 # internal blittable structs & [LibraryImport] declarations
    │   ├── Core/                    # OsResult, OsException, OsDeadline, OsFamilyKind, TypedDeviceBase, Utf8Path
    │   ├── DeviceTree/              # DeviceTree facade + immutable descriptors
    │   ├── Memory/                  # MemoryManager, NativeBuffer, OsSurface, SurfaceCpuMap, topology models
    │   ├── Waitset/                 # OsWaitset, WaitsetBinding, CancellationToken safe drain
    │   └── Devices/                 # 26 peripheral family wrappers (one file per family)
    └── tests/
        ├── native_host_lib/         # Host CMake building real nuttx/drivers/typed/ + abi_bridge.c -> shared lib
        └── NuttX.Typed.Tests/       # Real C<->C# ABI parity, DTB, Memory, Waitset & Peripheral integration tests
```

Note: Managed SDK sources live under `dotnet/` (never `host/`), so `module_catalog.py` and `BoardTreeLoader` never misclassify target-side C# code as host DeviceTree authoring sources.

## 3. Orthogonal Layering & Dependency DAG

```text
[Customer C# NativeAOT App]
            │
            ▼
┌──────────────────────────────────────────────────────────┐
│ Public Managed API (NuttX.Typed)                         │
│   Waitset/*    ──►  Devices/*, Core/*                    │
│   Devices/*    ──►  Memory/*, Core/*                     │
│   DeviceTree/* ──►  Memory/MemoryModels, Core/*          │
│   Memory/*     ──►  Core/*                               │
└───────────────────────────┬──────────────────────────────┘
                            │ internal blittable calls only
                            ▼
┌──────────────────────────────────────────────────────────┐
│ Internal Interop Layer (Interop/*)                       │
│   [assembly: DisableRuntimeMarshalling]                  │
│   [LibraryImport(NativeLib.Name, EntryPoint = "...")]    │
└──────────────┬──────────────────────────┬────────────────┘
               │ direct C symbols (461+)  │ thin bridge (~40 symbols)
               ▼                          ▼
┌───────────────────────────┐  ┌───────────────────────────┐
│ nuttx/drivers/typed/      │  │ native/abi_bridge.c       │
│ (unmodified C11 core,     │  │ - DTB device/default_dtb  │
│  platform, dma, waitset,  │  │   opaque field getters    │
│  surface, 26 families)    │  │ - sizeof(os_waitset*)     │
│                           │  │ - waitset_adapters export │
└───────────────────────────┘  └───────────────────────────┘
```

Layer invariants:
- `nuttx/` has **zero modifications** (`nuttx/AGENTS.md` compliance).
- `native/abi_bridge.c` links strictly against `NuttxBuild::DriverPublic`, compiles with `-Wall -Wextra -Werror`, holds **zero mutable global state** and **zero static pools**, and conditionally compiles per-family waitset adapter exports under `#if defined(CONFIG_OS_<FAM>)` (all enabled on non-`__NuttX__` host builds) so unused families incur zero link bloat.
- `Interop/` is strictly `internal`, 100% blittable (enforced at compile time by `[assembly: DisableRuntimeMarshalling]`), uses `byte` instead of `bool` in all P/Invoke signatures/structs, `nint`/`nuint` for pointer/size/uintptr fields, and `ulong`-backed `OsDeadline` to preserve 8-byte AAPCS alignment.
- `NativeLib.Name` defaults to `"*"` (NativeAOT static same-image symbol lookup per `designs/waitset.md` §5.1); host integration tests compile with `NUTTX_HOST_TEST` to bind the real compiled C shared library `typed_dotnet_host`.

## 4. Key Lifecycles, Ownership & Concurrency Invariants

### 4.1 Device Handle Lifecycle (`TypedDeviceBase`)
- Every peripheral handle is a 4-byte generational token (`uint RawHandle`).
- `TypedDeviceBase` manages a lock-free 3-state machine (`0 = Open`, `1 = Closing`, `2 = Closed`) via `Interlocked.CompareExchange` in `Close(OsDeadline)` and `Dispose()`:
  - If `os_<fam>_close(handle, deadline)` returns non-`OS_OK` (e.g. `OS_TIMEOUT` / `OS_BUSY`, where C cancels close and keeps the slot open), state rolls back `1 -> 0` so callers can `Abort()` and retry `Close()`.
  - **Idempotent Dispose**: Once transitioned to `Closed (2)`, subsequent `Dispose()` calls are safe no-ops; never issues double `os_<fam>_close`, and never performs blocking close in a GC finalizer.
  - **Fail-Fast Use-After-Dispose**: `GetHandleOrThrow()` throws `ObjectDisposedException` when not `Open`.
  - **Dual Error Ergonomics**: High-level methods throw `OsException` (carrying `OsResult`) on failure; `Try*` overloads return `OsResult` directly for zero-exception hot paths.
  - **Zero Heap Path Encoding**: `Open("/dev/typed/...")`, `OpenAlias("...")`, and `Open(DeviceDescriptor)` stack-allocate UTF-8 NUL-terminated bytes for short paths (`<= 128 B`).

### 4.2 Memory Ownership (`NativeBuffer` & `OsSurface`)
- `NativeBuffer` exclusively owns a block allocated via `os_dma_alloc` or `os_dma_alloc_from_heap`:
  - `AllocateInWindow(windowName, bytes, alignment)` resolves the physical `/memory-windows` range via `os_dma_get_memory_topology()`, finds all registered heaps contained within that window via `os_dma_get_heap_info()`, orders them by `(preference ASC, largest_free_bytes DESC)`, and attempts `os_dma_alloc_from_heap()` sequentially with `OS_NO_MEMORY` fallback across split shards.
  - `Dispose()` atomically clears the native pointer (`Interlocked.Exchange(ref _cpuAddress, 0)`) before calling `os_dma_free()`, eliminating double-free.
  - Finalizer calls `os_dma_free()` as a leak safety net (suppressed on normal `Dispose()`).
- `OsSurface` allocates its 32B/40B `os_surface` descriptor in pinned unmanaged memory (`NativeMemory.AllocZeroed`) for stable pointers during `os_display_commit` / `os_gfx2d_submit_batch`, and distinguishes four ownership kinds: `Owned` (`os_surface_free`), `DisplayManaged` (`os_display_fb_free` via owning `DisplayDevice`), `WrappedWritable` (`OS_SURFACE_EXTERNAL`, only accepts pinned `NativeBuffer` / `nint`), and `WrappedReadOnly`.
  - `DisplayDevice` tracks its live `DisplayManaged` `OsSurface` instances and releases them before `os_display_close()` (strictly Fail-Closed if `in_use` or mapped — never discards descriptor state on non-`OS_OK` free).
- `SurfaceCpuMap` (`IDisposable`) wraps `os_surface_map_cpu*` and deterministically invokes `os_surface_unmap_cpu` on `Dispose()`, making forgotten unmaps impossible under `using`.

### 4.3 Waitset & ISR Safety (`OsWaitset` & `WaitsetBinding`)
- **Zero Managed ISR Re-entry**: Managed delegates are never passed to C `os_*_listener` hooks. All hardware event bridging executes pure C trampolines inside `waitset_adapters.h` exported by `abi_bridge.c`.
- **Pinned Unmanaged Storage & Zero String Lifetime Hazards**:
  - `os_waitset`, `os_waitset_entry`, and per-family `os_waitset_<fam>` structs are allocated via `NativeMemory.AllocZeroed(size)` where `size` is queried at runtime from `abi_bridge.c` (`os_dotnet_waitset_sizes` / `os_dotnet_waitset_adapter_size`).
  - `block_watch` and `usb_dev_watch` resolve paths/aliases to immortal `const os_device_desc *` once inside `abi_bridge.c` (`os_platform_resolve_{alias,path}`) and bind via `os_waitset_{block,usb_dev}_watch_bind_device`, eliminating dangling `const char *` pointers on unbind.
- **Strict Fail-Closed Teardown Ordering**:
  - `WaitsetBinding.Dispose()` invokes C `unbind`/`detach` and **only calls `NativeMemory.Free` and removes itself from its parent `OsWaitset` when C returns `OS_OK`** (raw signal entries also permit `OS_NOT_FOUND`). On `OS_CANCELLED` / `OS_UNAVAILABLE` / `OS_BUSY`, unmanaged memory is retained (Fail-Closed) so in-flight ISRs never hit freed memory, and callers may retry.
  - `OsWaitset` tracks its active `WaitsetBinding` collection. `OsWaitset.Dispose()` follows a strict 4-step shutdown: (1) reject new binds/waits, (2) `os_waitset_abort`, (3) Fail-Closed unbind all tracked bindings, (4) `os_waitset_destroy` — freeing native `os_waitset` memory **only when `os_waitset_destroy() == OS_OK`** (never bypassed by a GC finalizer).
  - `OsWaitset.Wait(..., CancellationToken)` uses a per-wait dedicated native cancel entry, synchronously drains `CancellationTokenRegistration.Dispose()` (never `Unregister()`) before detaching/freeing the cancel entry, filters out the synthetic cancel event, and returns any real device events harvested in the same batch before throwing `OperationCanceledException`.

### 4.4 Device Tree Runtime Semantics (`DeviceTree`)
- Exposes read-only queries (`BoardName`, `SystemClockHz`, `BootFlags`, `GetExpectedFingerprint`, `GetChosenConsole`, `GetDevices`, `FindDevice`, `GetAliases`, `GetMemoryWindows`, `ResolvePath`, `ResolveAlias`, `GetDefaultDtbBytes` zero-copy `ReadOnlySpan<byte>`) and validated one-shot overlay (`IsValid`, `Check`, `ApplyOverlay`, `GetLastBootError`, `GetLastOverlayError`).
- `abi_bridge.c` reads `os_device_desc.state` strictly via `os_device_state_load_acq()` (acquire barrier) and exposes `DeviceDescriptor.NativeHandle` (`nint`) so all 26 families support `Open(DeviceDescriptor)`.

## 5. Verification Strategy

1. **Automated ABI Parity Gate**: C test helper exports `sizeof` and key `offsetof` for every interop struct; `AbiParityTests` asserts 100% match with C# `Unsafe.SizeOf<T>()` and `Marshal.OffsetOf<T>()`.
2. **Real C Integration Suite**: Host CMake compiles real `nuttx/drivers/typed/` (all 26 families + core + platform + dma + waitset + surface) + `abi_bridge.c` + minimal host mock backends into `typed_dotnet_host.dll`, exercised end-to-end by zero-NuGet console runner `NuttX.Typed.Tests`.
3. **Production AOT / Trim / Module & Hygiene Gates**:
   - All `dotnet build` / `dotnet run` commands use `--artifacts-path <repo>/build/dotnet-sdk` so **zero `bin/` or `obj/` directories** ever appear under `modules/` (preserving `check_architecture_boundaries.py` hygiene).
   - `dotnet build modules/DotNet/typed-sdk/dotnet/NuttX.Typed.csproj -c Release --artifacts-path build/dotnet-sdk` (zero warnings, zero AOT/trim warnings).
   - `abi_bridge.c` compiled with `-Wall -Wextra -Werror`.
   - Existing repo checks (`test_module_catalog.py`, `check_architecture_boundaries.py`) + verification that `module_catalog` discovers and resolves `DotNet.typed-sdk`.
