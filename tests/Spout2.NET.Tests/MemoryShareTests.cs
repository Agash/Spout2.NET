using Spout2.NET.Protocol;
using Spout2.NET.Tests.Support;

namespace Spout2.NET.Tests;

/// <summary>Senders of Spout 2.006 that share their frames through CPU memory.</summary>
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class MemoryShareTests
{
    private const int Width = 32;
    private const int Height = 16;

    [TestMethod]
    public void AFrameInMemory_IsReceivedAsATexture()
    {
        using var application = D3D11Application.Create();
        using FakeSender sender = new("memory", Record(Width, Height));
        using FrameCounter counter = new(sender.Name);
        using SpoutReceiver<D3D11Texture> receiver = application.Device.CreateReceiver(
            new SpoutReceiverOptions { SenderName = sender.Name }
        );
        using (SharedMemory frames = CreateFrames(sender.Name, Width, Height))
        {
            Write(frames, Picture.Draw(1, Width, Height));
            counter.Publish();
            SpoutSenderInfo info = Listed.Sender(sender.Name);
            Assert.IsTrue(info.SharesMemory);
            Assert.IsTrue(info.CopiesThroughCpu);
            Assert.IsNull(info.FindAdapter());
            Assert.AreEqual(SpoutFormat.Rgba8Unorm, info.Format);
            Assert.AreSequenceEqual(Picture.Draw(1, Width, Height), receiver.ReceivePixels());

            Write(frames, Picture.Draw(2, Width, Height));
            Assert.IsFalse(receiver.HasNewFrame);
            counter.Publish();
            Assert.IsTrue(receiver.HasNewFrame);
            receiver.Receive(
                (in frame) =>
                {
                    Assert.AreEqual((2, true), (frame.Number, frame.IsNew));
                    Assert.AreSequenceEqual(
                        Picture.Draw(2, Width, Height),
                        application.Read(frame.Texture)
                    );
                }
            );
        }

        // For another size the sender makes the map anew, which a receiver that held it would prevent.
        using (SharedMemory frames = CreateFrames(sender.Name, Width * 2, Height))
        {
            sender.Write(Record(Width * 2, Height));
            Write(frames, Picture.Draw(3, Width * 2, Height));
            counter.Publish();
            Assert.AreSequenceEqual(Picture.Draw(3, Width * 2, Height), receiver.ReceivePixels());
        }
    }

    [TestMethod]
    public void AFrameThatIsNotThere_IsNoFrame()
    {
        using var application = D3D11Application.Create();
        using FakeSender sender = new("no memory", Record(Width, Height));
        using SpoutReceiver<D3D11Texture> receiver = application.Device.CreateReceiver(
            new SpoutReceiverOptions { SenderName = sender.Name }
        );
        Assert.IsFalse(receiver.TryReceive(out _));
        Assert.AreEqual(SpoutReceiverState.Connected, receiver.State);
    }

    [TestMethod]
    public void ASenderWithATexture_SharesMemory_OnlyWithTheSettingAndTheMap()
    {
        string name = SenderNames.Create("setting");
        SenderRecord record = Record(Width, Height) with { SharedHandle = 0x40001234 };
        Assert.IsFalse(MemoryShare.IsUsedBy(name, record, isEnabled: true), "No map.");
        using (CreateFrames(name, Width, Height))
        {
            Assert.IsTrue(MemoryShare.IsUsedBy(name, record, isEnabled: true));
            Assert.IsFalse(MemoryShare.IsUsedBy(name, record, isEnabled: false));

            // Larger than the map, so it is no frame of this sender.
            SenderRecord larger = record with { Width = 1920, Height = 1080 };
            Assert.IsFalse(MemoryShare.IsUsedBy(name, larger, isEnabled: true));
        }

        // Spout 2.007 keeps its buffer of data under the same name.
        using (DataBuffer.Create(name, Width * Height * 4))
        {
            Assert.IsFalse(MemoryShare.IsUsedBy(name, record, isEnabled: true));
        }
    }

    private static SenderRecord Record(int width, int height) =>
        new() { Width = (uint)width, Height = (uint)height };

    private static SharedMemory CreateFrames(string sender, int width, int height) =>
        SharedMemory.CreateOrOpen(SpoutName.DataMap(sender), width * height * 4);

    private static void Write(SharedMemory frames, ReadOnlySpan<byte> pixels)
    {
        using SharedMemory.Lock held = frames.Acquire();
        pixels.CopyTo(held.Bytes);
    }
}
