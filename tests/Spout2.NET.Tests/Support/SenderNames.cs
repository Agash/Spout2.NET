using System.Globalization;

namespace Spout2.NET.Tests.Support;

internal static class SenderNames
{
    /// <summary>A name no other test run uses: the registry is the whole computer's.</summary>
    public static string Create(string purpose) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"Spout2.NET {purpose} {Environment.ProcessId}-{Guid.NewGuid():N}"
        );
}
