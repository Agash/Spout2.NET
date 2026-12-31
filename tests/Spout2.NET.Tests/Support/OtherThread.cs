using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;

namespace Spout2.NET.Tests.Support;

/// <summary>Work on a thread of its own: Spout's lock is a mutex, which one thread can take twice.</summary>
internal sealed class OtherThread
{
    private readonly Thread _thread;
    private ExceptionDispatchInfo? _error;

    [SuppressMessage(
        "Design",
        "CA1031",
        Justification = "An exception that leaves a thread ends the process, so Join throws it on the test's thread."
    )]
    private OtherThread(Action work)
    {
        _thread = new Thread(() =>
        {
            try
            {
                work();
            }
            catch (Exception error)
            {
                // Deliberately not logged: Join throws it on the test's thread.
                _error = ExceptionDispatchInfo.Capture(error);
            }
        });
        _thread.Start();
    }

    public static OtherThread Start(Action work) => new(work);

    /// <summary>Does the work and returns when it is done.</summary>
    public static void Run(Action work) => Start(work).Join();

    public void Join()
    {
        _thread.Join();
        _error?.Throw();
    }
}
