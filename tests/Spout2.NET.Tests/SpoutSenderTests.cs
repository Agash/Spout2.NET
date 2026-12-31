using System.Diagnostics.CodeAnalysis;
using Spout2.NET.Protocol;
using Spout2.NET.Tests.Support;

namespace Spout2.NET.Tests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class SpoutSenderTests
{
    private const int Width = 32;
    private const int Height = 16;

    [TestMethod]
    public void TheFirstFrame_RegistersTheSender_AndDisposeTakesItOut()
    {
        using var application = D3D11Application.Create();
        SpoutSender<D3D11Texture> sender = Sender(application, "registry");
        Assert.IsNull(sender.Info);
        Assert.IsNull(SpoutSenders.Find(sender.Name));

        Assert.IsTrue(sender.TrySend(application.Draw(1, Width, Height)));
        SpoutSenderInfo info = Listed.Sender(sender.Name);
        Assert.AreEqual(sender.Info, info);
        Assert.AreEqual((Width, Height), (info.Width, info.Height));
        Assert.AreEqual(SpoutFormat.Bgra8Unorm, info.Format);
        Assert.AreEqual(Environment.ProcessPath, info.ExecutablePath);
        Assert.IsNotNull(info.SharedHandle);
        Assert.IsFalse(info.SharesMemory);
        Assert.IsFalse(info.CopiesThroughCpu);
        Assert.Contains(info, SpoutSenders.GetAll());

        sender.Dispose();
        Assert.IsNull(SpoutSenders.Find(sender.Name));
        sender.Dispose();
        _ = Assert.ThrowsExactly<ObjectDisposedException>(() =>
            sender.TrySendPixels(new byte[4], 1, 1, SpoutFormat.Bgra8Unorm)
        );
    }

    [TestMethod]
    public void AName_InUseOrOutOfBounds_IsRefused()
    {
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> first = Sender(application, "taken");
        using SpoutSender<D3D11Texture> second = application.Device.CreateSender(first.Name);
        Assert.IsTrue(first.TrySend(application.Draw(1, Width, Height)));

        _ = Assert.ThrowsExactly<SpoutException>(() => application.Device.CreateSender(first.Name));
        _ = Assert.ThrowsExactly<SpoutException>(() =>
            second.TrySend(application.Draw(1, Width, Height))
        );
        _ = Assert.ThrowsExactly<ArgumentException>(() => application.Device.CreateSender(""));
        _ = Assert.ThrowsExactly<ArgumentException>(() =>
            application.Device.CreateSender(new string('x', 256))
        );
    }

    [TestMethod]
    public void AFrameOfAnotherSize_ChangesTheSender_OnceItIsPublished()
    {
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> sender = Sender(application, "resize");
        using SpoutReceiver<D3D11Texture> receiver = Receiver(application, sender);
        Assert.IsTrue(sender.TrySend(application.Draw(1, Width, Height)));
        receiver.Receive((in frame) => Assert.IsTrue(frame.SenderChanged));

        Assert.IsTrue(
            sender.TryBeginFrame(
                Width * 2,
                Height,
                SpoutFormat.Bgra8Unorm,
                out SpoutSenderFrame<D3D11Texture> larger
            )
        );
        using (larger)
        {
            Assert.AreEqual(Width, Listed.Sender(sender.Name).Width);
            application.Write(larger.Texture, Picture.Draw(2, Width * 2, Height));
            larger.Publish();
        }

        Assert.AreEqual(Width * 2, Listed.Sender(sender.Name).Width);
        receiver.Receive(
            (in frame) =>
            {
                Assert.IsTrue(frame.SenderChanged);
                Assert.IsTrue(frame.IsNew);
                Assert.AreEqual(Width * 2, frame.Width);
                Assert.AreSequenceEqual(
                    Picture.Draw(2, Width * 2, Height),
                    application.Read(frame.Texture)
                );
            }
        );
    }

    [TestMethod]
    public void AnOpenFrame_KeepsReceiversAndOtherFramesOut()
    {
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> sender = Sender(application, "open");
        D3D11Texture texture = application.Draw(1, Width, Height);
        Assert.IsTrue(sender.TrySend(texture));
        using SpoutReceiver<D3D11Texture> receiver = Receiver(application, sender);
        Assert.IsTrue(
            sender.TryBeginFrame(
                Width,
                Height,
                SpoutFormat.Bgra8Unorm,
                out SpoutSenderFrame<D3D11Texture> frame
            )
        );
        using (frame)
        {
            OtherThread.Run(() =>
            {
                Assert.IsFalse(receiver.TryReceive(out _));
                Assert.AreEqual(SpoutReceiverState.Connected, receiver.State);
            });
            _ = Assert.ThrowsExactly<InvalidOperationException>(() => sender.TrySend(texture));
            frame.Publish();
        }

        Assert.IsTrue(receiver.HasNewFrame);
        receiver.Receive((in received) => Assert.AreEqual(2, received.Number));
    }

    [TestMethod]
    [SuppressMessage("Reliability", "CA2000", Justification = "The test ends the frame itself.")]
    public void AFrame_EndsOnceAndOnItsThread()
    {
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> sender = Sender(application, "end");
        Assert.IsTrue(
            sender.TryBeginFrame(
                Width,
                Height,
                SpoutFormat.Bgra8Unorm,
                out SpoutSenderFrame<D3D11Texture> frame
            )
        );

        // Code with runtime async can carry a frame across an await, onto another thread.
        OtherThread.Run(() =>
            Assert.ThrowsExactly<InvalidOperationException>(() => sender.End(1, publish: true))
        );
        frame.Publish();
        Frames.Refuses<SpoutSenderFrame<D3D11Texture>, InvalidOperationException>(
            frame,
            static ended => ended.Publish()
        );
        Frames.Refuses<SpoutSenderFrame<D3D11Texture>, InvalidOperationException>(
            frame,
            static ended => _ = ended.Texture
        );
        Frames.Refuses<SpoutSenderFrame<D3D11Texture>, InvalidOperationException>(
            default,
            static none => none.Publish()
        );
        frame.Dispose();
        default(SpoutSenderFrame<D3D11Texture>).Dispose();
        Assert.AreEqual(1, sender.FramesPublished);
    }

    [TestMethod]
    public void AReceiverThatHoldsTheTexture_CostsTheSenderFrames()
    {
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> sender = Sender(application, "held");
        D3D11Texture texture = application.Draw(1, Width, Height);
        Assert.IsTrue(sender.TrySend(texture));
        using SpoutReceiver<D3D11Texture> receiver = Receiver(application, sender);
        receiver.Receive(
            (in frame) =>
                OtherThread.Run(() =>
                {
                    Assert.IsFalse(sender.TrySend(texture));
                    Assert.IsFalse(sender.TrySendPixels(new byte[4], 1, 1, SpoutFormat.Bgra8Unorm));
                    Assert.IsFalse(
                        sender.TryBeginFrame(Width, Height, SpoutFormat.Bgra8Unorm, out _)
                    );
                })
        );
        Assert.AreEqual(1, sender.FramesPublished);
        Assert.IsTrue(sender.TrySend(texture));
    }

    [TestMethod]
    public void AFrameWithoutSizeOrFormat_IsRefused()
    {
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> sender = Sender(application, "shape");
        _ = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            sender.TryBeginFrame(0, Height, SpoutFormat.Bgra8Unorm, out _)
        );
        _ = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            sender.TryBeginFrame(Width, -1, SpoutFormat.Bgra8Unorm, out _)
        );
        _ = Assert.ThrowsExactly<ArgumentException>(() =>
            sender.TryBeginFrame(Width, Height, SpoutFormat.Unknown, out _)
        );
    }

    [TestMethod]
    public void ATextureOfAnotherDevice_IsRefused()
    {
        using var application = D3D11Application.Create();
        using var other = D3D11Application.Create();
        using SpoutSender<D3D11Texture> sender = Sender(application, "foreign");
        _ = Assert.ThrowsExactly<ArgumentException>(() =>
            sender.TrySend(other.Draw(1, Width, Height))
        );
    }

    [TestMethod]
    public void FramesPerSecond_IsSmoothedAsInTheSdk()
    {
        ManualTime time = new();
        using var application = D3D11Application.Create(
            options: new SpoutDeviceOptions { TimeProvider = time }
        );
        using SpoutSender<D3D11Texture> sender = Sender(application, "rate");
        D3D11Texture texture = application.Draw(1, Width, Height);
        Assert.IsTrue(sender.TrySend(texture));
        Assert.IsNull(sender.FramesPerSecond);
        for (int i = 0; i < 10; i++)
        {
            time.Advance(TimeSpan.FromMilliseconds(20));
            Assert.IsTrue(sender.TrySend(texture));
        }

        Assert.AreEqual(50, sender.FramesPerSecond.GetValueOrDefault(), 1e-9);
        time.Advance(TimeSpan.FromMilliseconds(10));
        Assert.IsTrue(sender.TrySend(texture));
        Assert.AreEqual(
            (0.95 * 50) + (0.05 * 100),
            sender.FramesPerSecond.GetValueOrDefault(),
            1e-9
        );
    }

    [TestMethod]
    public void WriteMetadata_ReachesTheReceiver()
    {
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> sender = Sender(application, "metadata");
        using SpoutReceiver<D3D11Texture> receiver = Receiver(application, sender);
        byte[] metadata = new byte[8192];
        Assert.IsFalse(receiver.TryReadMetadata(metadata, out _));

        // Before the first frame, so it is there with it.
        sender.WriteMetadata("first text"u8);
        Assert.IsTrue(sender.TrySend(application.Draw(1, Width, Height)));
        _ = receiver.ReceivePixels();
        Assert.IsTrue(receiver.TryReadMetadata(metadata, out int length));
        Assert.AreEqual(4096, length);
        Assert.IsTrue(metadata.AsSpan().StartsWith("first text\0"u8));

        sender.WriteMetadata("next"u8);
        Assert.IsTrue(receiver.TryReadMetadata(metadata.AsSpan(0, 6), out length));
        Assert.AreEqual(6, length);
        Assert.IsTrue(metadata.AsSpan().StartsWith("next\0"u8));
        _ = Assert.ThrowsExactly<ArgumentException>(() => sender.WriteMetadata(new byte[4097]));
    }

    [TestMethod]
    public void ALockLeftByAProgramThatDied_IsTakenOver()
    {
        CapturingLoggerFactory log = new();
        using var application = D3D11Application.Create(
            options: new SpoutDeviceOptions { LoggerFactory = log }
        );
        using SpoutSender<D3D11Texture> sender = Sender(application, "abandoned");
        D3D11Texture texture = application.Draw(4, Width, Height);
        Assert.IsTrue(sender.TrySend(texture));
        using Mutex access = new(initiallyOwned: false, SpoutName.AccessMutex(sender.Name));

        // A mutex whose thread ends is abandoned, like that of a process that ends.
        OtherThread.Run(() => access.WaitOne());
        using SpoutReceiver<D3D11Texture> receiver = Receiver(application, sender);
        Assert.AreSequenceEqual(Picture.Draw(4, Width, Height), receiver.ReceivePixels());
        Assert.Contains(sender.Name, log.Single(37).Message);

        OtherThread.Run(() => access.WaitOne());
        Assert.IsTrue(sender.TrySend(texture));
        Assert.Contains(sender.Name, log.Single(13).Message);
    }

    private static SpoutSender<D3D11Texture> Sender(D3D11Application application, string purpose) =>
        application.Device.CreateSender(SenderNames.Create(purpose));

    private static SpoutReceiver<D3D11Texture> Receiver(
        D3D11Application application,
        SpoutSender<D3D11Texture> sender
    ) => application.Device.CreateReceiver(new SpoutReceiverOptions { SenderName = sender.Name });
}
