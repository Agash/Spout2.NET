using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Spout2.NET.Native;

namespace Spout2.NET;

// A Windows timer finer than a millisecond. Other timers and sleeps wait whole ticks, 15.6 ms unless some program asks
// for less, which would add up to a frame of latency to every received one.
internal sealed class HighResolutionTimer : WaitHandle
{
    // SAFETY: the timer is open until Dispose, and what the calls read are locals.
    private readonly WaitHandle[] _signals;
    private readonly WaitHandle[] _others;

    // Every wait ends early when the interrupt is signalled.
    public HighResolutionTimer(WaitHandle interrupt)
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

            SafeWaitHandle = new SafeWaitHandle(timer, ownsHandle: true);
        }

        _signals = [this, interrupt];
        _others = [interrupt, interrupt];
    }

    public void Wait(TimeSpan time)
    {
        unsafe
        {
            // Negative counts from now.
            long due = -time.Ticks;
            if (
                NativeMethods.SetWaitableTimerEx(
                    SafeWaitHandle.DangerousGetHandle(),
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

        _ = WaitAny(_signals);
    }

    // Waits for another signal instead, for a time at most.
    public void WaitFor(WaitHandle signal, TimeSpan limit)
    {
        _others[0] = signal;
        _ = WaitAny(_others, limit);
    }
}
