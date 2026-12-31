namespace Spout2.NET.Protocol;

// A sender's frame count: a named semaphore that starts at 1 and that the sender raises by one with every frame.
// Whoever wants the count takes one and gives it back, which tells the count in between: the number of frames. A
// sender that does not count leaves it at 0.
internal sealed class FrameCounter(string sender) : IDisposable
{
    private const int Attempts = 16;

    // Whoever is first makes it, as in the SDK.
    private readonly Semaphore _semaphore = new(
        initialCount: 1,
        int.MaxValue,
        SpoutName.CountSemaphore(sender)
    );

    public void Publish() => _ = _semaphore.Release();

    // The number of frames so far, or null for a sender that does not count them. A count can be one too low while
    // another receiver reads it, so it can step back, and only a higher one is a new frame.
    public long? Read()
    {
        SpinWait spin = default;
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            if (_semaphore.WaitOne(0))
            {
                int count = _semaphore.Release();
                return count > 0 ? count : null;
            }

            // The only one there is is with another receiver: the sender has counted nothing.
            spin.SpinOnce(sleep1Threshold: -1);
        }

        return null;
    }

    public void Dispose() => _semaphore.Dispose();
}
