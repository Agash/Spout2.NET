using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Spout2.NET.Native;

namespace Spout2.NET;

// A Windows timer finer than a millisecond. Other timers and sleeps wait whole ticks, 15.6 ms unless some program asks
// for less, which would add up to a frame of latency to every received one.
internal sealed class HighResolutionTimer : IDisposable
{
    // SAFETY: the timer is open until Dispose, a wait keeps the other handle open by its caller's promise, and what the
    // calls read are locals.
    private const uint Infinite = uint.MaxValue;

    private readonly SafeWaitHandle _timer;

    public HighResolutionTimer()
    {
        unsafe
        {
            nint timer = NativeMethods.CreateWaitableTimerExW(
                lpTimerAttributes: null,
                lpTimerName: null,
                NativeMethods.CREATE_WAITABLE_TIMER_HIGH_RESOLUTION,
                NativeMethods.TIMER_ALL_ACCESS
            );
            if (timer == 0)
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            _timer = new SafeWaitHandle(timer, ownsHandle: true);
        }
    }

    // Waits until one of the handles is signalled, for a time at most.
    public static void WaitAny(SafeWaitHandle first, SafeWaitHandle second, TimeSpan limit) =>
        WaitAny(first, second, (uint)Math.Min(limit.TotalMilliseconds, int.MaxValue));

    // Waits for the time, or less when the other handle is signalled.
    public void Wait(TimeSpan time, SafeWaitHandle interrupt)
    {
        unsafe
        {
            // Negative counts from now.
            long due = -time.Ticks;
            if (
                NativeMethods.SetWaitableTimerEx(
                    _timer.DangerousGetHandle(),
                    &due,
                    0,
                    pfnCompletionRoutine: null,
                    lpArgToCompletionRoutine: null,
                    WakeContext: null,
                    0
                ) == 0
            )
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }
        }

        WaitAny(_timer, interrupt, Infinite);
    }

    public void Dispose() => _timer.Dispose();

    private static void WaitAny(SafeWaitHandle first, SafeWaitHandle second, uint milliseconds)
    {
        unsafe
        {
            nint* handles = stackalloc nint[]
            {
                first.DangerousGetHandle(),
                second.DangerousGetHandle(),
            };
            if (
                NativeMethods.WaitForMultipleObjects(2, handles, 0, milliseconds)
                == NativeMethods.WAIT_FAILED
            )
            {
                throw new InvalidOperationException("The wait for a frame failed.");
            }
        }
    }
}
