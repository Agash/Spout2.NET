using System.Runtime.InteropServices;
using Spout2.NET.Native;

namespace Spout2.NET.Direct3D;

// The size and format of a frame.
[StructLayout(LayoutKind.Auto)]
internal readonly record struct FrameShape(int Width, int Height, SpoutFormat Format)
{
    // The bytes of one row, without padding.
    public int RowLength => checked(Width * SpoutFormats.BytesPerPixel(Format));

    // A shape the application states, which has to describe a frame.
    public static FrameShape Checked(int width, int height, SpoutFormat format)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        return format == SpoutFormat.Unknown
            ? throw new ArgumentException("A frame needs a format.", nameof(format))
            : new FrameShape(width, height, format);
    }

    // The bytes the rows take at a stride: every one, the last without its padding.
    public int PixelsLength(int stride)
    {
        int row = RowLength;
        ArgumentOutOfRangeException.ThrowIfLessThan(stride, row);
        return checked((stride * (Height - 1)) + row);
    }

    // A texture of this shape with one mip level and one slice, which is what Spout shares.
    public D3D11_TEXTURE2D_DESC Describe(
        D3D11_BIND_FLAG binding,
        D3D11_RESOURCE_MISC_FLAG sharing = default
    ) =>
        new()
        {
            Width = (uint)Width,
            Height = (uint)Height,
            MipLevels = 1,
            ArraySize = 1,
            Format = (DXGI_FORMAT)Format,
            SampleDesc = new DXGI_SAMPLE_DESC { Count = 1 },
            Usage = D3D11_USAGE.D3D11_USAGE_DEFAULT,
            BindFlags = (uint)binding,
            MiscFlags = (uint)sharing,
        };

    public override string ToString() => $"{Width}x{Height} {Format}";
}
