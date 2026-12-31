using Spout2.NET.Direct3D;
using Spout2.NET.Native;

namespace Spout2.NET.Protocol;

// Spout's lock around a shared texture (spoutFrameCount::CheckTextureAccess): the texture's own keyed mutex when it
// has one, and otherwise a named mutex. The wait is 67 ms for both.
internal abstract class TextureAccess : IDisposable
{
    // Whether the lock orders the GPU's work of those who take it, and not only the CPU's.
    public abstract bool OrdersGpuWork { get; }

    public static TextureAccess For(string sender, ComPtr<ID3D11Texture2D> texture) =>
        ((D3D11_RESOURCE_MISC_FLAG)D3D11Context.Describe(texture).MiscFlags).HasFlag(
            D3D11_RESOURCE_MISC_FLAG.D3D11_RESOURCE_MISC_SHARED_KEYEDMUTEX
        )
            ? new KeyedMutexAccess(texture.Query<IDXGIKeyedMutex>())
            : new NamedMutexAccess(sender);

    // It belongs to the thread that took it.
    public abstract AccessResult Enter();

    public abstract void Exit();

    public abstract void Dispose();
}
