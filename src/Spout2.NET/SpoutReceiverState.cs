namespace Spout2.NET;

/// <summary>What a receiver found when it last looked for its sender.</summary>
public enum SpoutReceiverState
{
    /// <summary>There is no such sender.</summary>
    NoSender = 0,

    /// <summary>The sender's frames can be received.</summary>
    Connected,

    /// <summary>
    /// The sender's texture is on another GPU than the receiver's device. A receiver on a device for
    /// <see cref="SpoutSenderInfo.FindAdapter"/> can open it.
    /// </summary>
    OtherAdapter,
}
