namespace Spout2.NET.Tests.Support;

/// <summary>The GPUs the tests run on.</summary>
internal static class TestAdapters
{
    /// <summary>
    /// Gets the first GPU, or Windows' software rasterizer where there is none, as on hosted runners. Spout works the same
    /// on either.
    /// </summary>
    public static SpoutAdapter Default { get; } =
        SpoutAdapter.GetAll().OrderBy(static adapter => adapter.IsSoftware).First();

    /// <summary>Two GPUs, for what happens between them.</summary>
    public static (SpoutAdapter First, SpoutAdapter Second) RequireTwo()
    {
        SpoutAdapter[] adapters =
        [
            .. SpoutAdapter.GetAll().Where(static adapter => !adapter.IsSoftware),
        ];
        return adapters.Length > 1
            ? (adapters[0], adapters[1])
            : throw new AssertInconclusiveException("This computer has one GPU.");
    }
}
