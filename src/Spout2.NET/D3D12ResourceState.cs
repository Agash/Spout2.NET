using System.Diagnostics.CodeAnalysis;

namespace Spout2.NET;

/// <summary>The states a Direct3D 12 texture changes hands in (<c>D3D12_RESOURCE_STATES</c>).</summary>
[Flags]
public enum D3D12ResourceState
{
    /// <summary><c>D3D12_RESOURCE_STATE_COMMON</c>, which is <c>PRESENT</c> as well.</summary>
    [SuppressMessage(
        "Design",
        "CA1008",
        Justification = "Direct3D 12 calls the state that, and it is one a texture is in."
    )]
    Common = 0,

    /// <summary><c>D3D12_RESOURCE_STATE_RENDER_TARGET</c>.</summary>
    RenderTarget = 1 << 2,

    /// <summary><c>D3D12_RESOURCE_STATE_UNORDERED_ACCESS</c>.</summary>
    UnorderedAccess = 1 << 3,

    /// <summary><c>D3D12_RESOURCE_STATE_NON_PIXEL_SHADER_RESOURCE</c>.</summary>
    NonPixelShaderResource = 1 << 6,

    /// <summary><c>D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE</c>.</summary>
    PixelShaderResource = 1 << 7,

    /// <summary><c>D3D12_RESOURCE_STATE_COPY_DEST</c>.</summary>
    CopyDestination = 1 << 10,

    /// <summary><c>D3D12_RESOURCE_STATE_COPY_SOURCE</c>.</summary>
    CopySource = 1 << 11,
}
