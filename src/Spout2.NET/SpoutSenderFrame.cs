using Spout2.NET.Direct3D;

namespace Spout2.NET;

/// <summary>
/// The next frame of a sender, open for rendering into the shared texture. Disposing it without
/// <see cref="Publish"/> discards it.
/// </summary>
/// <typeparam name="TTexture">The textures of the device's graphics API.</typeparam>
public readonly ref struct SpoutSenderFrame<TTexture> : IDisposable
    where TTexture : struct
{
    private readonly SpoutSender<TTexture>? _sender;
    private readonly long _frame;
    private readonly FrameShape _shape;

    internal SpoutSenderFrame(SpoutSender<TTexture> sender, long frame, FrameShape shape)
    {
        _sender = sender;
        _frame = frame;
        _shape = shape;
    }

    /// <summary>
    /// Gets the shared texture. It is valid until the frame ends, and holds an earlier frame's image, or none.
    /// Direct3D 12 finds it and leaves it in <see cref="D3D12ResourceState.Common"/>.
    /// </summary>
    public TTexture Texture => Sender.TextureOf(_frame);

    /// <summary>Gets the frame's width.</summary>
    public int Width => _shape.Width;

    /// <summary>Gets the frame's height.</summary>
    public int Height => _shape.Height;

    /// <summary>Gets the frame's format.</summary>
    public SpoutFormat Format => _shape.Format;

    private SpoutSender<TTexture> Sender =>
        _sender ?? throw new InvalidOperationException("There is no frame.");

    /// <summary>Waits until the GPU has rendered the frame, and hands it to receivers.</summary>
    /// <remarks>
    /// The rendering has to be submitted: to the device's immediate context, its Direct3D 12 queue or its OpenGL context.
    /// </remarks>
    public void Publish()
    {
        if (!Sender.IsOpen(_frame))
        {
            throw new InvalidOperationException("The frame has ended.");
        }

        Sender.End(_frame, publish: true);
    }

    /// <summary>Discards the frame, unless it was published.</summary>
    public void Dispose() => _sender?.End(_frame, publish: false);
}
