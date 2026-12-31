namespace Spout2.NET.Protocol;

// The named mutex the sender and its receivers share.
internal sealed class NamedMutexAccess(string sender) : TextureAccess
{
    private readonly Mutex _mutex = new(initiallyOwned: false, SpoutName.AccessMutex(sender));

    public override bool OrdersGpuWork => false;

    public override AccessResult Enter()
    {
        try
        {
            return _mutex.WaitOne(SharedMemory.TimeoutMilliseconds)
                ? AccessResult.Taken
                : AccessResult.Busy;
        }
        catch (AbandonedMutexException)
        {
            // Not logged here: the sender or receiver logs it with its name. The texture is what the other side last
            // wrote.
            return AccessResult.TakenOver;
        }
    }

    public override void Exit() => _mutex.ReleaseMutex();

    public override void Dispose() => _mutex.Dispose();
}
