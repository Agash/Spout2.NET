using System.Runtime.InteropServices;

namespace Spout2.NET.Tests.Support;

/// <summary>
/// A frame the SDK received: the sender's count, the size, the index the picture carries, and the picture's hash.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct PeerFrame(
    long Number,
    int Width,
    int Height,
    uint Index,
    ulong Hash
);
