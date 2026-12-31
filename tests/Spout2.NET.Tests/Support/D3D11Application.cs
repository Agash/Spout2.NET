using System.Diagnostics.CodeAnalysis;
using Spout2.NET.Direct3D;
using Spout2.NET.Native;

namespace Spout2.NET.Tests.Support;

/// <summary>A Direct3D 11 application.</summary>
internal sealed class D3D11Application(SpoutD3D11Device device) : TestApplication<D3D11Texture>
{
    // SAFETY: the textures are alive until Dispose.
    private readonly List<ComPtr<ID3D11Texture2D>> _textures = [];

    public override SpoutD3D11Device Device => device;

    [SuppressMessage(
        "Reliability",
        "CA2000",
        Justification = "The application disposes its device."
    )]
    public static D3D11Application Create(
        SpoutAdapter? adapter = null,
        SpoutDeviceOptions? options = null
    ) => new(SpoutD3D11Device.Create(adapter ?? TestAdapters.Default, options));

    public override D3D11Texture CreateTexture(int width, int height) =>
        CreateTexture(width, height, SpoutFormat.Bgra8Unorm);

    public D3D11Texture CreateTexture(
        int width,
        int height,
        SpoutFormat format,
        D3D11_RESOURCE_MISC_FLAG sharing = default
    )
    {
        ComPtr<ID3D11Texture2D> texture = device.Direct3D.CreateTexture(
            new FrameShape(width, height, format).Describe(
                D3D11_BIND_FLAG.D3D11_BIND_SHADER_RESOURCE
                    | D3D11_BIND_FLAG.D3D11_BIND_RENDER_TARGET,
                sharing
            )
        );
        _textures.Add(texture);
        return unsafe(new D3D11Texture(texture.Address));
    }

    public override void Write(D3D11Texture texture, ReadOnlySpan<byte> pixels) =>
        device.Direct3D.Write(
            pixels,
            ShapeOf(texture).RowLength,
            unsafe(new ComPtr<ID3D11Texture2D>(texture.NativePointer))
        );

    public override byte[] Read(D3D11Texture texture)
    {
        FrameShape shape = ShapeOf(texture);
        byte[] pixels = new byte[shape.PixelsLength(shape.RowLength)];
        device.Direct3D.Read(
            unsafe(new ComPtr<ID3D11Texture2D>(texture.NativePointer)),
            shape,
            pixels,
            shape.RowLength
        );
        return pixels;
    }

    protected override void Dispose(bool disposing)
    {
        foreach (ComPtr<ID3D11Texture2D> texture in _textures)
        {
            texture.Dispose();
        }

        base.Dispose(disposing);
    }
}
