namespace Spout2.NET;

// Spout's lock is a mutex, which belongs to the thread that took it. The compiler keeps a ref struct from crossing an
// await in most code, and not in code with runtime async, so the end of a frame checks.
internal static class ThreadOwnership
{
    public static void Require(int thread)
    {
        if (Environment.CurrentManagedThreadId != thread)
        {
            throw new InvalidOperationException(
                "A frame ends on the thread that opened it; do not await while it is open."
            );
        }
    }
}
