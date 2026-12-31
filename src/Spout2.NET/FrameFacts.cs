using Spout2.NET.Direct3D;

namespace Spout2.NET;

// What is known of a frame, which a copy of it shares.
internal sealed record FrameFacts(
    SpoutSenderInfo Sender,
    FrameShape Shape,
    long? Number,
    TimeSpan ObservedAt
);
