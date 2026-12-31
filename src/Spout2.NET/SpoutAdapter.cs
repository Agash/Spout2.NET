using System.Collections.Immutable;
using Spout2.NET.Direct3D;

namespace Spout2.NET;

/// <summary>A GPU, as DXGI enumerates it.</summary>
/// <param name="Luid">The GPU's locally unique identifier, which holds until the system restarts.</param>
/// <param name="Name">The GPU's name.</param>
/// <param name="IsSoftware">Whether it is the software rasterizer (WARP) and no GPU.</param>
public sealed record SpoutAdapter(long Luid, string Name, bool IsSoftware)
{
    /// <summary>The GPUs, and the software rasterizer, in DXGI's order: the first is the system's default.</summary>
    /// <returns>The adapters.</returns>
    public static ImmutableArray<SpoutAdapter> GetAll() => DxgiAdapters.GetAll();
}
