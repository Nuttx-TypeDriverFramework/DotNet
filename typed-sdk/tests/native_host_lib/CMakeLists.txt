cmake_minimum_required(VERSION 3.20)
project(typed_dotnet_host LANGUAGES C)

set(CMAKE_C_STANDARD 11)
set(CMAKE_C_STANDARD_REQUIRED ON)
set(CMAKE_C_EXTENSIONS OFF)

if(WIN32)
  set(CMAKE_WINDOWS_EXPORT_ALL_SYMBOLS ON)
endif()

get_filename_component(SDK_DIR "${CMAKE_CURRENT_LIST_DIR}/../.." REALPATH)
get_filename_component(REPO_ROOT "${SDK_DIR}/../../.." REALPATH)
set(NUTTX_DIR "${REPO_ROOT}/nuttx")
set(HOST_TESTS_DIR "${NUTTX_DIR}/drivers/typed/tests")

set(CONFIG_OS_ADC ON)
set(CONFIG_OS_ADC_STREAM ON)
set(CONFIG_OS_BLOCK ON)
set(CONFIG_OS_CAN ON)
set(CONFIG_OS_CRC ON)
set(CONFIG_OS_DAC ON)
set(CONFIG_OS_DISPLAY ON)
set(CONFIG_OS_ETH ON)
set(CONFIG_OS_GFX2D ON)
set(CONFIG_OS_GPIO ON)
set(CONFIG_OS_I2C ON)
set(CONFIG_OS_INPUT ON)
set(CONFIG_OS_JPEG ON)
set(CONFIG_OS_MTD ON)
set(CONFIG_OS_PWM ON)
set(CONFIG_OS_RNG ON)
set(CONFIG_OS_RTC ON)
set(CONFIG_OS_SDMMC ON)
set(CONFIG_OS_SPI ON)
set(CONFIG_OS_TIMER ON)
set(CONFIG_OS_UART ON)
set(CONFIG_OS_USB_DEV ON)
set(CONFIG_OS_USB_SERIAL ON)
set(CONFIG_OS_USB_BULK ON)
set(CONFIG_OS_USB_MSC ON)
set(CONFIG_OS_USB_NET ON)
set(CONFIG_OS_WDT ON)

set(TYPED_NEED_SURFACE OFF)
set(TYPED_NEED_MULTI_SESSION OFF)
set(TYPED_NEED_SHARED_BUS OFF)

set(TYPED_FAMILY_SRCS
  "${NUTTX_DIR}/drivers/typed/core/core.c"
  "${NUTTX_DIR}/drivers/typed/core/fifo_gate.c"
  "${NUTTX_DIR}/drivers/typed/core/listener_watcher.c"
  "${NUTTX_DIR}/drivers/typed/core/waitset.c"
  "${NUTTX_DIR}/drivers/typed/platform/dtb_decode.c"
  "${NUTTX_DIR}/drivers/typed/platform/boot.c"
  "${NUTTX_DIR}/drivers/typed/platform/resolve_checked.c"
  "${NUTTX_DIR}/drivers/typed/platform/dma_topology.c"
  "${NUTTX_DIR}/drivers/typed/platform/dma_heap.c"
  "${NUTTX_DIR}/drivers/typed/platform/dma_map.c"
)

file(GLOB _typed_family_manifests CONFIGURE_DEPENDS "${NUTTX_DIR}/drivers/typed/*/family.cmake")
list(SORT _typed_family_manifests)
foreach(_fam_cmake IN LISTS _typed_family_manifests)
  include("${_fam_cmake}")
endforeach()

if(TYPED_NEED_SURFACE)
  list(APPEND TYPED_FAMILY_SRCS "${NUTTX_DIR}/drivers/typed/platform/surface.c")
endif()
if(TYPED_NEED_MULTI_SESSION)
  list(APPEND TYPED_FAMILY_SRCS "${NUTTX_DIR}/drivers/typed/core/multi_session.c")
endif()
if(TYPED_NEED_SHARED_BUS)
  list(APPEND TYPED_FAMILY_SRCS "${NUTTX_DIR}/drivers/typed/core/shared_bus.c")
endif()

list(REMOVE_ITEM TYPED_FAMILY_SRCS "${NUTTX_DIR}/drivers/typed/net/netdev_bridge.c")
list(APPEND TYPED_FAMILY_SRCS
  "${HOST_TESTS_DIR}/host_netdev_bridge.c"
  "${HOST_TESTS_DIR}/host_dma_backend.c"
  "${HOST_TESTS_DIR}/host_wqueue.c"
  "${HOST_TESTS_DIR}/host_runtime.c"
  "${HOST_TESTS_DIR}/host_time_stub.c"
)

add_library(typed_dotnet_host SHARED
  ${TYPED_FAMILY_SRCS}
  "${SDK_DIR}/native/abi_bridge.c"
  "${CMAKE_CURRENT_LIST_DIR}/abi_layout_export.c"
  "${CMAKE_CURRENT_LIST_DIR}/host_fixture.c"
)

target_include_directories(typed_dotnet_host PRIVATE
  "${HOST_TESTS_DIR}/host_include"
  "${HOST_TESTS_DIR}/wqueue_host_include"
  "${NUTTX_DIR}"
  "${SDK_DIR}/native/include"
)

target_compile_options(typed_dotnet_host PRIVATE
  -Wall
  -Wextra
  -Werror
  -idirafter "${NUTTX_DIR}/include"
)

target_compile_definitions(typed_dotnet_host PRIVATE
  CONFIG_OS_BLOCK_AUTOMOUNT=1
)

if(WIN32)
  target_compile_definitions(typed_dotnet_host PRIVATE
    "OS_DOTNET_ABI_EXPORT=__declspec(dllexport)"
  )
endif()

set_target_properties(typed_dotnet_host PROPERTIES
  PREFIX ""
  RUNTIME_OUTPUT_DIRECTORY "${CMAKE_BINARY_DIR}"
  LIBRARY_OUTPUT_DIRECTORY "${CMAKE_BINARY_DIR}"
  ARCHIVE_OUTPUT_DIRECTORY "${CMAKE_BINARY_DIR}"
)
