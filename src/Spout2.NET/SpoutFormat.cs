namespace Spout2.NET;

/// <summary>
/// The pixel format of a shared texture. The values are <c>DXGI_FORMAT</c> values, so a format that has no
/// name here is still carried through as its DXGI number.
/// </summary>
public enum SpoutFormat
{
    /// <summary>No format, or one the sender did not state.</summary>
    Unknown = 0,

    /// <summary>32-bit float RGBA (<c>DXGI_FORMAT_R32G32B32A32_FLOAT</c>), linear.</summary>
    Rgba32Float = 2,

    /// <summary>16-bit float RGBA (<c>DXGI_FORMAT_R16G16B16A16_FLOAT</c>), linear scRGB.</summary>
    Rgba16Float = 10,

    /// <summary>16-bit normalized RGBA (<c>DXGI_FORMAT_R16G16B16A16_UNORM</c>).</summary>
    Rgba16Unorm = 11,

    /// <summary>10-bit RGB with 2-bit alpha (<c>DXGI_FORMAT_R10G10B10A2_UNORM</c>).</summary>
    Rgb10A2Unorm = 24,

    /// <summary>8-bit RGBA (<c>DXGI_FORMAT_R8G8B8A8_UNORM</c>).</summary>
    Rgba8Unorm = 28,

    /// <summary>8-bit RGBA with the sRGB transfer (<c>DXGI_FORMAT_R8G8B8A8_UNORM_SRGB</c>).</summary>
    Rgba8UnormSrgb = 29,

    /// <summary>8-bit BGRA (<c>DXGI_FORMAT_B8G8R8A8_UNORM</c>), Spout's default.</summary>
    Bgra8Unorm = 87,

    /// <summary>8-bit BGR with unused alpha (<c>DXGI_FORMAT_B8G8R8X8_UNORM</c>).</summary>
    Bgrx8Unorm = 88,

    /// <summary>8-bit BGRA with the sRGB transfer (<c>DXGI_FORMAT_B8G8R8A8_UNORM_SRGB</c>).</summary>
    Bgra8UnormSrgb = 91,
}
