namespace Spout2.NET;

/// <summary>Which sender a receiver takes frames from, and how it waits for them.</summary>
public sealed record SpoutReceiverOptions
{
    /// <summary>
    /// Gets or initializes the sender's name, or null to follow the active sender. The sender need not be there yet.
    /// </summary>
    public string? SenderName { get; init; }

    /// <summary>
    /// Gets or initializes a value indicating whether <see cref="SpoutReceiver{TTexture}.RunAsync"/> waits for the
    /// sender's sync event in place of reading its frame count. Each signal wakes one receiver, so it suits a sender
    /// with a single one. Without the event it reads the count.
    /// </summary>
    public bool WaitForFrameSync { get; init; }

    /// <summary>
    /// Gets or initializes the time between two looks at the sender's frame count in
    /// <see cref="SpoutReceiver{TTexture}.RunAsync"/>.
    /// </summary>
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromMilliseconds(1);

    /// <summary>
    /// Gets or initializes the time between two frames of a sender that does not count them, whose frames
    /// <see cref="SpoutReceiver{TTexture}.RunAsync"/> cannot tell apart.
    /// </summary>
    public TimeSpan UncountedFrameInterval { get; init; } = TimeSpan.FromSeconds(1.0 / 60);

    /// <summary>
    /// Gets or initializes the time between two looks for the sender while there is none, and the longest wait for its
    /// sync event.
    /// </summary>
    public TimeSpan ReconnectInterval { get; init; } = TimeSpan.FromMilliseconds(100);
}
