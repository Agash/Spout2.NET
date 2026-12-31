using Spout2.NET.Direct3D;
using Spout2.NET.Protocol;

namespace Spout2.NET;

// A sender of Spout 2.006 that shares its frames through CPU memory: each is copied to a texture of the receiver's.
internal sealed class MemoryConnection<TTexture>(
    SpoutDevice<TTexture> device,
    SpoutSenderInfo info,
    in SenderRecord record
) : SenderConnection<TTexture>(info, record, device.Options.TimeProvider)
    where TTexture : struct
{
    private readonly SenderRecord _record = record;

    public override FrameTexture<TTexture> Texture { get; } =
        FrameTexture<TTexture>.CreateShared(
            device,
            new FrameShape((int)record.Width, (int)record.Height, MemoryShare.Format),
            shaderWritable: false
        );

    // Only the receiver works on the texture.
    public override bool OrdersGpuWork => true;

    public override AccessResult Enter()
    {
        if (HasReceived && !HasNewFrame)
        {
            // It is in the texture.
            return AccessResult.Taken;
        }

        using SharedMemoryView frame = MemoryShare.Open(Info.Name, _record);
        if (!frame.IsOpen)
        {
            return AccessResult.Busy;
        }

        device.Direct3D.Write(frame.Bytes, Texture.Shape.RowLength, Texture.Direct3D);
        return AccessResult.Taken;
    }

    // The sender's memory was given back once it was copied.
    public override void Exit() { }

    public override void Dispose()
    {
        Texture.Dispose();
        base.Dispose();
    }
}
