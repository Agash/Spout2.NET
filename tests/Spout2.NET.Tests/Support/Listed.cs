namespace Spout2.NET.Tests.Support;

/// <summary>What Spout's registry lists.</summary>
internal static class Listed
{
    /// <summary>A sender the test expects to be there.</summary>
    public static SpoutSenderInfo Sender(string name) =>
        SpoutSenders.Find(name)
        ?? throw new AssertFailedException($"The sender \"{name}\" is not listed.");
}
