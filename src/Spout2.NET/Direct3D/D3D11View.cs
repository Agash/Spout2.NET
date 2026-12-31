using Spout2.NET.Native;

namespace Spout2.NET.Direct3D;

// The texture itself, which its owner keeps alive.
internal sealed class D3D11View(ComPtr<ID3D11Texture2D> texture) : TextureView<D3D11Texture>
{
    // SAFETY: whoever owns the view owns the texture, and disposes both together.
    public override D3D11Texture Texture { get; } = unsafe(new D3D11Texture(texture.Address));

    public override void Dispose() { }
}
