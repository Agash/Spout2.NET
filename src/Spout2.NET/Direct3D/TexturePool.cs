using Spout2.NET.Native;

namespace Spout2.NET.Direct3D;

// The textures frames are copied to, used again while the sender's size and format stay the same. A copy may
// outlive the receiver, so one that comes back after disposal is released.
internal sealed class TexturePool<TTexture>(SpoutDevice<TTexture> device) : IDisposable
    where TTexture : struct
{
    // Copies usually wait in a short queue, an encoder's for example.
    private const int MaxPooled = 8;

    private readonly Lock _gate = new();
    private readonly Stack<FrameTexture<TTexture>> _free = new();
    private FrameShape _shape;
    private bool _disposed;

    public FrameTexture<TTexture> Rent(FrameShape shape)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_shape != shape)
            {
                Clear();
                _shape = shape;
            }
            else if (_free.TryPop(out FrameTexture<TTexture>? texture))
            {
                return texture;
            }
        }

        // Another API opens the copy by its shared handle.
        return device.NeedsSharedTextures
            ? FrameTexture<TTexture>.CreateShared(device, shape, shaderWritable: false)
            : new FrameTexture<TTexture>(
                device,
                device.Direct3D.CreateTexture(
                    shape.Describe(
                        D3D11_BIND_FLAG.D3D11_BIND_RENDER_TARGET
                            | D3D11_BIND_FLAG.D3D11_BIND_SHADER_RESOURCE
                    )
                ),
                shape,
                0
            );
    }

    public void Return(FrameTexture<TTexture> texture)
    {
        lock (_gate)
        {
            if (!_disposed && _shape == texture.Shape && _free.Count < MaxPooled)
            {
                _free.Push(texture);
                return;
            }
        }

        texture.Dispose();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            Clear();
        }
    }

    private void Clear()
    {
        while (_free.TryPop(out FrameTexture<TTexture>? texture))
        {
            texture.Dispose();
        }
    }
}
