using Spout2.NET.Direct3D;
using Spout2.NET.Native;
using Spout2.NET.Protocol;

namespace Spout2.NET;

// A sender that shares a texture.
internal sealed class TextureConnection<TTexture> : SenderConnection<TTexture>
    where TTexture : struct
{
    private readonly TextureAccess _access;

    // Takes the opened texture over.
    public TextureConnection(
        SpoutDevice<TTexture> device,
        SpoutSenderInfo info,
        in SenderRecord record,
        ComPtr<ID3D11Texture2D> texture
    )
        : base(info, record, device.Options.TimeProvider)
    {
        // The texture itself is right about its shape; the record of a Direct3D 9 sender has other formats.
        D3D11_TEXTURE2D_DESC description = D3D11Context.Describe(texture);
        Texture = new FrameTexture<TTexture>(
            device,
            texture,
            new FrameShape(
                (int)description.Width,
                (int)description.Height,
                (SpoutFormat)description.Format
            ),
            record.Handle
        );
        _access = TextureAccess.For(info.Name, texture);
    }

    public override FrameTexture<TTexture> Texture { get; }

    public override bool OrdersGpuWork => _access.OrdersGpuWork;

    public override AccessResult Enter() => _access.Enter();

    public override void Exit() => _access.Exit();

    public override void Dispose()
    {
        _access.Dispose();
        Texture.Dispose();
        base.Dispose();
    }
}
