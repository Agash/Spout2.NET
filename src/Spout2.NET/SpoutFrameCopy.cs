using Spout2.NET.Direct3D;

namespace Spout2.NET;

/// <summary>
/// A copy of a frame in a texture of the receiver's, made with <see cref="SpoutFrame{TTexture}.Copy"/>. It stays valid
/// after the receiver is disposed. The texture is used again for a later copy once this one is disposed.
/// </summary>
/// <typeparam name="TTexture">The textures of the device's graphics API.</typeparam>
public sealed class SpoutFrameCopy<TTexture> : IDisposable
    where TTexture : struct
{
    private readonly SpoutDevice<TTexture> _device;
    private readonly TexturePool<TTexture> _pool;
    private readonly FrameFacts _facts;
    private FrameTexture<TTexture>? _texture;

    internal SpoutFrameCopy(
        SpoutDevice<TTexture> device,
        TexturePool<TTexture> pool,
        FrameTexture<TTexture> texture,
        FrameFacts facts
    )
    {
        if (!texture.View.TryLock())
        {
            throw new SpoutException("The copy of the frame could not be handed to OpenGL.");
        }

        _device = device;
        _pool = pool;
        _texture = texture;
        _facts = facts;
    }

    /// <summary>Gets the sender.</summary>
    public SpoutSenderInfo Sender => _facts.Sender;

    /// <summary>
    /// Gets the texture, which is valid until the copy is disposed. Direct3D 12 finds it and leaves it in
    /// <see cref="D3D12ResourceState.Common"/>.
    /// </summary>
    public TTexture Texture => Held.View.Texture;

    /// <summary>Gets the frame's width.</summary>
    public int Width => _facts.Shape.Width;

    /// <summary>Gets the frame's height.</summary>
    public int Height => _facts.Shape.Height;

    /// <summary>Gets the frame's format.</summary>
    public SpoutFormat Format => _facts.Shape.Format;

    /// <summary>Gets the sender's count of its frames, or null when it does not count them.</summary>
    public long? Number => _facts.Number;

    /// <summary>
    /// Gets when the receiver took the frame, on the device's clock: <see cref="TimeProvider.GetTimestamp"/> as a time
    /// span.
    /// </summary>
    public TimeSpan ObservedAt => _facts.ObservedAt;

    /// <summary>Gets the bytes <see cref="CopyPixelsTo"/> writes without padding.</summary>
    public int PixelsLength => _facts.Shape.PixelsLength(_facts.Shape.RowLength);

    private FrameTexture<TTexture> Held
    {
        get
        {
            FrameTexture<TTexture>? texture = _texture;
            ObjectDisposedException.ThrowIf(texture is null, this);
            return texture;
        }
    }

    /// <summary>
    /// Copies the frame on the GPU, on the device's context or queue behind the application's own work.
    /// </summary>
    /// <param name="destination">
    /// A texture of the device, of the frame's size. Direct3D copies only to a format of the same layout; OpenGL
    /// converts.
    /// </param>
    public void CopyTo(TTexture destination) => Held.CopyTo(destination, nameof(destination));

    /// <summary>Copies the frame to CPU memory and waits for it.</summary>
    /// <param name="destination">Receives the rows, the top one first.</param>
    /// <param name="stride">
    /// The bytes from one row to the next, or null to write them without padding.
    /// </param>
    public void CopyPixelsTo(Span<byte> destination, int? stride = null) =>
        Held.CopyPixelsTo(destination, stride);

    /// <summary>Gives the texture back, once the GPU has read it.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _texture, value: null) is { } texture)
        {
            _device.Release(texture.View, ordersGpuWork: true);
            _pool.Return(texture);
        }
    }
}
