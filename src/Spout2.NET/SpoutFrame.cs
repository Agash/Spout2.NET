using System.Diagnostics.CodeAnalysis;
using Spout2.NET.Direct3D;

namespace Spout2.NET;

/// <summary>
/// A frame in the sender's own texture, open for reading. The sender waits until it is disposed. To keep the image, use
/// <see cref="Copy"/>.
/// </summary>
/// <typeparam name="TTexture">The textures of the device's graphics API.</typeparam>
public readonly ref struct SpoutFrame<TTexture> : IDisposable
    where TTexture : struct
{
    private readonly SpoutReceiver<TTexture>? _receiver;
    private readonly long _frame;

    internal SpoutFrame(
        SpoutReceiver<TTexture> receiver,
        long frame,
        FrameFacts facts,
        bool isNew,
        bool senderChanged
    )
    {
        _receiver = receiver;
        _frame = frame;
        Facts = facts;
        IsNew = isNew;
        SenderChanged = senderChanged;
    }

    /// <summary>Gets the sender.</summary>
    public SpoutSenderInfo Sender => Facts.Sender;

    /// <summary>
    /// Gets the sender's texture, to be read and not written. It is valid until the frame ends. Direct3D 12 finds it and
    /// leaves it in <see cref="D3D12ResourceState.Common"/>.
    /// </summary>
    public TTexture Texture => Held.View.Texture;

    /// <summary>Gets the frame's width.</summary>
    public int Width => Facts.Shape.Width;

    /// <summary>Gets the frame's height.</summary>
    public int Height => Facts.Shape.Height;

    /// <summary>Gets the frame's format.</summary>
    public SpoutFormat Format => Facts.Shape.Format;

    /// <summary>Gets the sender's count of its frames, or null when it does not count them.</summary>
    public long? Number => Facts.Number;

    /// <summary>
    /// Gets a value indicating whether the sender published the frame since the receiver's last one. It is true for every
    /// frame of a sender that does not count them.
    /// </summary>
    public bool IsNew { get; }

    /// <summary>
    /// Gets a value indicating whether the sender, its size or its format is another than for the receiver's last frame.
    /// The texture is another one then.
    /// </summary>
    public bool SenderChanged { get; }

    /// <summary>
    /// Gets when the receiver took the frame, on the device's clock: <see cref="TimeProvider.GetTimestamp"/> as a time
    /// span. Spout does not carry the time a frame was made.
    /// </summary>
    public TimeSpan ObservedAt => Facts.ObservedAt;

    /// <summary>Gets the bytes <see cref="CopyPixelsTo"/> writes without padding.</summary>
    public int PixelsLength => Facts.Shape.PixelsLength(Facts.Shape.RowLength);

    [field: AllowNull]
    private FrameFacts Facts
    {
        get => field ?? throw new InvalidOperationException("There is no frame.");
        init;
    }

    private FrameTexture<TTexture> Held =>
        (_receiver ?? throw new InvalidOperationException("There is no frame.")).TextureOf(_frame);

    /// <summary>
    /// Copies the frame on the GPU, on the device's context or queue behind the application's own work.
    /// </summary>
    /// <param name="destination">
    /// A texture of the device, of the frame's size. Direct3D copies only to a format of the same layout; OpenGL
    /// converts.
    /// </param>
    public void CopyTo(TTexture destination) => Held.CopyTo(destination, nameof(destination));

    /// <summary>
    /// Copies the frame to CPU memory and waits for it, for screenshots and image processing. A frame for a renderer or
    /// an encoder stays on the GPU with <see cref="CopyTo"/>.
    /// </summary>
    /// <param name="destination">Receives the rows, the top one first.</param>
    /// <param name="stride">
    /// The bytes from one row to the next, or null to write them without padding.
    /// </param>
    public void CopyPixelsTo(Span<byte> destination, int? stride = null) =>
        Held.CopyPixelsTo(destination, stride);

    /// <summary>Copies the frame on the GPU to a texture of the receiver's, to keep it after this one ends.</summary>
    /// <returns>The copy.</returns>
    public SpoutFrameCopy<TTexture> Copy()
    {
        SpoutReceiver<TTexture> receiver = _receiver
            ?? throw new InvalidOperationException("There is no frame.");
        return receiver.Copy(_frame, Facts);
    }

    /// <summary>Gives the texture back to the sender, once the GPU has read it.</summary>
    public void Dispose() => _receiver?.End(_frame);
}
