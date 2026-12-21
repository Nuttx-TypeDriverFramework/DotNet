if(CONFIG_DOTNET_TYPED_SDK)
  nuttx_add_driver(SOURCES native/abi_bridge.c native/thread_sched.c)
endif()
