using Spout2.NET.Native;

namespace Spout2.NET.Protocol;

// The mutex of a texture made with one, which is taken and released on the GPU's timeline.
internal sealed class KeyedMutexAccess(ComPtr<IDXGIKeyedMutex> mutex) : TextureAccess
{
    // SAFETY: the mutex is alive until Dispose.
    public override bool OrdersGpuWork => true;

    // A timeout is not a failure to Direct3D: only S_OK is the lock.
    public override AccessResult Enter() =>
        unsafe(mutex.Object.AcquireSync(0, SharedMemory.TimeoutMilliseconds)).Value == 0
            ? AccessResult.Taken
            : AccessResult.Busy;

    public override void Exit()
    {
        unsafe
        {
            mutex.Object.ReleaseSync(0);
        }
    }

    public override void Dispose() => mutex.Dispose();
}
