/* Pure POSIX thread scheduling bridge for DotNet.typed-sdk. */

#ifndef __DOTNET_TYPED_SDK_THREAD_SCHED_H
#define __DOTNET_TYPED_SDK_THREAD_SCHED_H

#ifdef __cplusplus
extern "C" {
#endif

int GetCurrentThreadPriority(void);
int GetCurrentThreadPolicy(void);
int SetCurrentThreadPriority(int priority);
int SetCurrentThreadPolicy(int policy);

#ifdef __cplusplus
}
#endif

#endif /* __DOTNET_TYPED_SDK_THREAD_SCHED_H */
