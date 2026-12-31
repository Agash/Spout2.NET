using System.Globalization;

namespace Spout2.NET.Tests.Support;

/// <summary>What an SDK receiver got.</summary>
internal sealed record PeerReceipt(IReadOnlyList<PeerFrame> Frames, string? Metadata)
{
    public static PeerReceipt Parse(string output)
    {
        List<PeerFrame> frames = [];
        string? metadata = null;
        foreach (string line in output.ReplaceLineEndings("\n").Split('\n'))
        {
            if (line.StartsWith("META ", StringComparison.Ordinal))
            {
                metadata = line["META ".Length..];
            }
            else if (line.Split(' ') is ["FRAME", _, _, _, _, _] and var parts)
            {
                frames.Add(
                    new PeerFrame(
                        Number<long>(parts[1]),
                        Number<int>(parts[2]),
                        Number<int>(parts[3]),
                        Number<uint>(parts[4]),
                        Number<ulong>(parts[5])
                    )
                );
            }
        }

        return new PeerReceipt(frames, metadata);
    }

    /// <summary>Asserts that each frame is the picture whose index it carries, and none is older than the one before.</summary>
    public void AssertPictures(int width, int height)
    {
        // The SDK reads through two staging textures in turn, so what it reads first can be one that is still empty.
        PeerFrame[] drawn = [.. Frames.Where(static frame => frame.Index != 0)];
        Assert.IsGreaterThanOrEqualTo(2, drawn.Length);
        foreach (PeerFrame frame in drawn)
        {
            Assert.AreEqual((width, height), (frame.Width, frame.Height));
            Assert.AreEqual(
                Picture.Hash(Picture.Draw(frame.Index, width, height)),
                frame.Hash,
                $"Frame {frame.Index}."
            );
        }

        for (int i = 1; i < drawn.Length; i++)
        {
            // The SDK gives the texture back with its copy still queued. The copy runs when the SDK next maps a staging
            // texture, so it can be of the frame after, which then comes twice.
            Assert.IsGreaterThanOrEqualTo(drawn[i - 1].Index, drawn[i].Index);
            Assert.IsGreaterThan(drawn[i - 1].Number, drawn[i].Number);
        }
    }

    private static T Number<T>(string text)
        where T : IParsable<T> => T.Parse(text, CultureInfo.InvariantCulture);
}
