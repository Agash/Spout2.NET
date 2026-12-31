namespace Spout2.NET;

/// <summary>How a sender publishes.</summary>
public sealed record SpoutSenderOptions
{
    /// <summary>
    /// Gets or initializes a value indicating whether each frame signals Spout's sync event, which wakes a receiver
    /// that waits for it. Several receivers share one event, and each signal wakes one of them.
    /// </summary>
    public bool SignalFrameSync { get; init; }

    /// <summary>
    /// Gets or initializes a value indicating whether compute shaders can write the shared texture (unordered access),
    /// for frames rendered into it with <see cref="SpoutSender{TTexture}.TryBeginFrame"/>. 8-bit BGRA allows that on
    /// most GPUs, the sRGB formats on none.
    /// </summary>
    public bool ShaderWritable { get; init; }

    /// <summary>Gets or initializes the most bytes of metadata the sender publishes.</summary>
    public int MetadataCapacity { get; init; } = 4096;
}
