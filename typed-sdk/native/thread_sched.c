/* Pure POSIX thread scheduling wrapper for DotNet.typed-sdk. */

#include <dotnet_typed_sdk/thread_sched.h>

#include <pthread.h>
#include <sched.h>
#include <syslog.h>

int GetCurrentThreadPriority(void)
{
  int policy = 0;
  struct sched_param sched_param = { 0 };
  int ret = pthread_getschedparam(pthread_self(), &policy, &sched_param);

  if (ret != 0)
    {
      syslog(LOG_DEBUG,
             "GetCurrentThreadPriority: pthread_getschedparam failed, ret=%d\n",
             ret);
      return -ret;
    }

  syslog(LOG_DEBUG,
         "GetCurrentThreadPriority: policy=%d, priority=%d\n",
         policy, sched_param.sched_priority);
  return sched_param.sched_priority;
}

int GetCurrentThreadPolicy(void)
{
  int policy = 0;
  struct sched_param sched_param = { 0 };
  int ret = pthread_getschedparam(pthread_self(), &policy, &sched_param);

  if (ret != 0)
    {
      syslog(LOG_DEBUG,
             "GetCurrentThreadPolicy: pthread_getschedparam failed, ret=%d\n",
             ret);
      return -ret;
    }

  syslog(LOG_DEBUG,
         "GetCurrentThreadPolicy: policy=%d, priority=%d\n",
         policy, sched_param.sched_priority);
  return policy;
}

int SetCurrentThreadPriority(int priority)
{
  int policy = 0;
  struct sched_param sched_param = { 0 };
  int ret = pthread_getschedparam(pthread_self(), &policy, &sched_param);

  if (ret != 0)
    {
      syslog(LOG_DEBUG,
             "SetCurrentThreadPriority: pthread_getschedparam failed, ret=%d, requested=%d\n",
             ret, priority);
      return -ret;
    }

  sched_param.sched_priority = priority;
  ret = pthread_setschedparam(pthread_self(), policy, &sched_param);
  if (ret != 0)
    {
      syslog(LOG_DEBUG,
             "SetCurrentThreadPriority: pthread_setschedparam failed, ret=%d, policy=%d, requested=%d\n",
             ret, policy, priority);
      return -ret;
    }

  syslog(LOG_DEBUG,
         "SetCurrentThreadPriority: success, policy=%d, priority=%d\n",
         policy, priority);
  return 0;
}

int SetCurrentThreadPolicy(int policy)
{
  int current_policy = 0;
  struct sched_param sched_param = { 0 };
  int ret = pthread_getschedparam(pthread_self(), &current_policy, &sched_param);

  if (ret != 0)
    {
      syslog(LOG_DEBUG,
             "SetCurrentThreadPolicy: pthread_getschedparam failed, ret=%d, requested=%d\n",
             ret, policy);
      return -ret;
    }

  ret = pthread_setschedparam(pthread_self(), policy, &sched_param);
  if (ret != 0)
    {
      syslog(LOG_DEBUG,
             "SetCurrentThreadPolicy: pthread_setschedparam failed, ret=%d, current_policy=%d, requested=%d, priority=%d\n",
             ret, current_policy, policy, sched_param.sched_priority);
      return -ret;
    }

  syslog(LOG_DEBUG,
         "SetCurrentThreadPolicy: success, previous_policy=%d, policy=%d, priority=%d\n",
         current_policy, policy, sched_param.sched_priority);
  return 0;
}
