namespace Spout2.NET;

/// <summary>Sharing failed: the registry of senders, a sender's texture, or the graphics API's part in it.</summary>
public sealed class SpoutException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="SpoutException"/> class.</summary>
    public SpoutException() { }

    /// <summary>Initializes a new instance of the <see cref="SpoutException"/> class.</summary>
    /// <param name="message">What failed.</param>
    public SpoutException(string message)
        : base(message) { }

    /// <summary>Initializes a new instance of the <see cref="SpoutException"/> class.</summary>
    /// <param name="message">What failed.</param>
    /// <param name="innerException">The failure behind it.</param>
    public SpoutException(string message, Exception innerException)
        : base(message, innerException) { }
}
