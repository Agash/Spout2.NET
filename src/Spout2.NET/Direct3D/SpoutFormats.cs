using Spout2.NET.Native;

namespace Spout2.NET.Direct3D;

// What the library has to know about a format besides its number.
internal static class SpoutFormats
{
    // Direct3D 9 senders (the SDK's SpoutDX9) record D3D9 formats, and some senders none; the SDK reads all of
    // them as BGRA.
    private const uint D3DFormatA8R8G8B8 = 21;
    private const uint D3DFormatX8R8G8B8 = 22;

    public static SpoutFormat FromRecord(uint format) =>
        format is 0 or D3DFormatA8R8G8B8 or D3DFormatX8R8G8B8
            ? SpoutFormat.Bgra8Unorm
            : (SpoutFormat)format;

    // The formats a frame moves through CPU memory in: every one that has a name.
    public static int BytesPerPixel(SpoutFormat format) =>
        format switch
        {
            SpoutFormat.Rgba32Float => 16,
            SpoutFormat.Rgba16Float or SpoutFormat.Rgba16Unorm => 8,
            SpoutFormat.Rgb10A2Unorm
            or SpoutFormat.Rgba8Unorm
            or SpoutFormat.Rgba8UnormSrgb
            or SpoutFormat.Bgra8Unorm
            or SpoutFormat.Bgrx8Unorm
            or SpoutFormat.Bgra8UnormSrgb => 4,
            _ => throw new ArgumentException(
                $"Frames in {format} do not move through CPU memory.",
                nameof(format)
            ),
        };

    // Whether Direct3D copies between textures of the two formats: only within a typeless family. It ignores
    // any other copy without an error.
    public static bool AreCopyable(SpoutFormat left, SpoutFormat right) =>
        left == right || Family(left) == Family(right);

    private static DXGI_FORMAT Family(SpoutFormat format) =>
        (DXGI_FORMAT)format switch
        {
            >= DXGI_FORMAT.DXGI_FORMAT_R32G32B32A32_TYPELESS
            and <= DXGI_FORMAT.DXGI_FORMAT_R32G32B32A32_SINT =>
                DXGI_FORMAT.DXGI_FORMAT_R32G32B32A32_TYPELESS,
            >= DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_TYPELESS
            and <= DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_SINT =>
                DXGI_FORMAT.DXGI_FORMAT_R16G16B16A16_TYPELESS,
            >= DXGI_FORMAT.DXGI_FORMAT_R10G10B10A2_TYPELESS
            and <= DXGI_FORMAT.DXGI_FORMAT_R10G10B10A2_UINT =>
                DXGI_FORMAT.DXGI_FORMAT_R10G10B10A2_TYPELESS,
            >= DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_TYPELESS
            and <= DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_SINT =>
                DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_TYPELESS,
            DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM or DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM_SRGB =>
                DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_TYPELESS,
            DXGI_FORMAT.DXGI_FORMAT_B8G8R8X8_UNORM or DXGI_FORMAT.DXGI_FORMAT_B8G8R8X8_UNORM_SRGB =>
                DXGI_FORMAT.DXGI_FORMAT_B8G8R8X8_TYPELESS,
            DXGI_FORMAT other => other,
        };
}
