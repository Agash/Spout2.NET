namespace Spout2.NET.Direct3D;

// A Direct3D 11 texture of Spout's or the library's as the application's graphics API sees it.
internal abstract class TextureView<TTexture> : IDisposable
    where TTexture : struct
{
    public abstract TTexture Texture { get; }

    // Whether the application's API holds the texture, and Direct3D 11 must keep off it.
    public virtual bool IsLocked => false;

    // Hands the texture to the application's API, with the Direct3D 11 work on it done.
    public virtual bool TryLock() => true;

    // Hands it back to Direct3D 11, ordered behind the application's work.
    public virtual void Unlock() { }

    public abstract void Dispose();
}
