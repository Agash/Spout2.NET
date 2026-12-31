using Spout2.NET.Native;

namespace Spout2.NET.Direct3D;

// The shared texture opened on the application's Direct3D 12 device.
internal sealed class D3D12View(ComPtr<ID3D12Resource> resource) : TextureView<D3D12Texture>
{
    // SAFETY: the view holds the reference that keeps the resource alive.
    public override D3D12Texture Texture { get; } = unsafe(new D3D12Texture(resource.Address));

    public override void Dispose() => resource.Dispose();
}
