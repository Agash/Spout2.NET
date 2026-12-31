using Spout2.NET.Direct3D;

namespace Spout2.NET.OpenGL;

// An OpenGL texture on the memory of a Direct3D 11 one, whose rows start at the top.
internal sealed class OpenGLView(OpenGLInterop interop, uint name, nint linked)
    : TextureView<OpenGLTexture>
{
    private bool _locked;
    private bool _disposed;

    public override OpenGLTexture Texture { get; } = new(name) { IsTopDown = true };

    public override bool IsLocked => _locked;

    public override bool TryLock() => _locked = interop.TryLock(linked);

    public override void Unlock()
    {
        if (_locked)
        {
            interop.Unlock(linked);
            _locked = false;
        }
    }

    public override void Dispose()
    {
        // Without its context, it goes with the context.
        if (_disposed || !interop.IsCurrent)
        {
            return;
        }

        _disposed = true;
        Unlock();
        interop.Unlink(name, linked);
    }
}
