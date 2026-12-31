using Spout2.NET.Tests.Support;

namespace Spout2.NET.Tests;

/// <summary>
/// What sharing promises an application whichever API it draws with. The other side is a Direct3D 11 application on
/// a device of its own, or the Spout SDK in another process.
/// </summary>
public abstract class SharingTests<TTexture>(TestContext context)
    where TTexture : struct
{
    private const int Width = 64;
    private const int Height = 40;

    private CancellationToken Cancellation => context.CancellationToken;

    [TestMethod]
    public void TrySend_AFrame_IsReceivedWhole()
    {
        using TestApplication<TTexture> application = CreateApplication();
        string name = SenderNames.Create("send");
        using SpoutSender<TTexture> sender = application.Device.CreateSender(name);
        Assert.IsTrue(sender.TrySend(application.Draw(3, Width, Height)));

        using D3D11Application other = CreateOther(application);
        using SpoutReceiver<D3D11Texture> receiver = Receiver(other, name);
        receiver.Receive(
            (in frame) =>
            {
                Assert.AreEqual((Width, Height), (frame.Width, frame.Height));
                Assert.AreEqual(SpoutFormat.Bgra8Unorm, frame.Format);
                Assert.AreSequenceEqual(Picture.Draw(3, Width, Height), other.Read(frame.Texture));
            }
        );
    }

    [TestMethod]
    public void TrySend_TexturesInTurn_SendsEach()
    {
        using TestApplication<TTexture> application = CreateApplication();
        string name = SenderNames.Create("turns");
        using SpoutSender<TTexture> sender = application.Device.CreateSender(name);
        using D3D11Application other = CreateOther(application);
        using SpoutReceiver<D3D11Texture> receiver = Receiver(other, name);

        // As a swap chain or a pool hands them out.
        TTexture[] textures =
        [
            .. Enumerable.Range(0, 5).Select(_ => application.CreateTexture(Width, Height)),
        ];
        for (uint index = 1; index <= 10; index++)
        {
            TTexture texture = textures[index % textures.Length];
            application.Write(texture, Picture.Draw(index, Width, Height));
            Assert.IsTrue(sender.TrySend(texture));
            Assert.AreSequenceEqual(Picture.Draw(index, Width, Height), receiver.ReceivePixels());
        }

        Assert.AreEqual(10, sender.FramesPublished);
    }

    [TestMethod]
    public void TrySendPixels_AFrame_IsReceivedWhole()
    {
        using TestApplication<TTexture> application = CreateApplication();
        string name = SenderNames.Create("pixels");
        using SpoutSender<TTexture> sender = application.Device.CreateSender(name);
        byte[] picture = Picture.Draw(4, Width, Height);
        Assert.IsTrue(sender.TrySendPixels(picture, Width, Height, SpoutFormat.Bgra8Unorm));

        using D3D11Application other = CreateOther(application);
        using SpoutReceiver<D3D11Texture> receiver = Receiver(other, name);
        Assert.AreSequenceEqual(picture, receiver.ReceivePixels());
    }

    [TestMethod]
    public void TryBeginFrame_DrawnInto_IsReceivedWhole()
    {
        using TestApplication<TTexture> application = CreateApplication();
        string name = SenderNames.Create("draw");
        using SpoutSender<TTexture> sender = application.Device.CreateSender(name);
        Assert.IsTrue(
            sender.TryBeginFrame(
                Width,
                Height,
                SpoutFormat.Bgra8Unorm,
                out SpoutSenderFrame<TTexture> frame
            )
        );
        using (frame)
        {
            Assert.AreEqual(
                (Width, Height, SpoutFormat.Bgra8Unorm),
                (frame.Width, frame.Height, frame.Format)
            );
            application.Write(frame.Texture, Picture.Draw(7, Width, Height));
            frame.Publish();
        }

        using D3D11Application other = CreateOther(application);
        using SpoutReceiver<D3D11Texture> receiver = Receiver(other, name);
        Assert.AreSequenceEqual(Picture.Draw(7, Width, Height), receiver.ReceivePixels());

        // One that is not published leaves things as they were.
        Assert.IsTrue(sender.TryBeginFrame(Width, Height, SpoutFormat.Bgra8Unorm, out frame));
        frame.Dispose();
        Assert.AreEqual(1, sender.FramesPublished);
        Assert.IsFalse(receiver.HasNewFrame);
    }

    [TestMethod]
    public void TryReceive_AFrame_IsReadInPlaceAndCopied()
    {
        using TestApplication<TTexture> application = CreateApplication();
        using D3D11Application other = CreateOther(application);
        string name = SenderNames.Create("receive");
        using SpoutSender<D3D11Texture> sender = other.Device.CreateSender(name);
        Assert.IsTrue(sender.TrySend(other.Draw(5, Width, Height)));

        byte[] picture = Picture.Draw(5, Width, Height);
        TTexture target = application.CreateTexture(Width, Height);
        using SpoutReceiver<TTexture> receiver = Receiver(application, name);
        receiver.Receive(
            (in frame) =>
            {
                Assert.AreSequenceEqual(picture, application.Read(frame.Texture));
                frame.CopyTo(target);
                byte[] pixels = new byte[frame.PixelsLength];
                frame.CopyPixelsTo(pixels);
                Assert.AreSequenceEqual(picture, pixels);

                // OpenGL has the frame back after pixels were read through Direct3D.
                Assert.AreSequenceEqual(picture, application.Read(frame.Texture));
            }
        );
        Assert.AreSequenceEqual(picture, application.Read(target));
    }

    [TestMethod]
    public void Copy_OfAFrame_StaysWhenTheSenderGoesOn()
    {
        using TestApplication<TTexture> application = CreateApplication();
        using D3D11Application other = CreateOther(application);
        string name = SenderNames.Create("copy");
        using SpoutSender<D3D11Texture> sender = other.Device.CreateSender(name);
        using SpoutReceiver<TTexture> receiver = Receiver(application, name);
        Assert.IsTrue(sender.TrySend(other.Draw(1, Width, Height)));
        SpoutFrameCopy<TTexture> copy = receiver.ReceiveCopy();
        using (copy)
        {
            Assert.IsTrue(sender.TrySend(other.Draw(2, Width, Height)));
            Assert.AreSequenceEqual(Picture.Draw(2, Width, Height), receiver.ReceivePixels());

            byte[] picture = Picture.Draw(1, Width, Height);
            Assert.AreEqual(1, copy.Number);
            Assert.AreEqual(name, copy.Sender.Name);
            Assert.AreEqual(
                (Width, Height, SpoutFormat.Bgra8Unorm),
                (copy.Width, copy.Height, copy.Format)
            );
            Assert.AreSequenceEqual(picture, application.Read(copy.Texture));
            byte[] pixels = new byte[copy.PixelsLength];
            copy.CopyPixelsTo(pixels);
            Assert.AreSequenceEqual(picture, pixels);
            TTexture target = application.CreateTexture(Width, Height);
            copy.CopyTo(target);
            Assert.AreSequenceEqual(picture, application.Read(target));
        }

        _ = Assert.ThrowsExactly<ObjectDisposedException>(() => copy.Texture);
        copy.Dispose();
    }

    [TestMethod]
    public void CopyTo_ATextureOfAnotherSize_IsRefused()
    {
        using TestApplication<TTexture> application = CreateApplication();
        string name = SenderNames.Create("size");
        using SpoutSender<TTexture> sender = application.Device.CreateSender(name);
        Assert.IsTrue(sender.TrySend(application.Draw(1, Width, Height)));
        TTexture smaller = application.CreateTexture(Width / 2, Height);
        using SpoutReceiver<TTexture> receiver = Receiver(application, name);
        receiver.Receive(
            (in frame) =>
                Frames.Refuses<SpoutFrame<TTexture>, ArgumentException>(frame, taken =>
                    taken.CopyTo(smaller)
                )
        );
    }

    [TestMethod]
    public void TrySend_NoTexture_IsRefused()
    {
        using TestApplication<TTexture> application = CreateApplication();
        using SpoutSender<TTexture> sender = application.Device.CreateSender(
            SenderNames.Create("none")
        );
        _ = Assert.ThrowsExactly<ArgumentException>(() => sender.TrySend(default));
        Assert.IsNull(sender.Info);
    }

    /// <summary>
    /// Spout's lock orders the CPU's work and not the GPU's. A side that gives it back with a copy still queued shows
    /// the frame before or after the counted one about every other time while the sender works flat out.
    /// </summary>
    [TestMethod]
    public void AReader_GetsTheCountedFrame_WhileTheSenderRuns()
    {
        using TestApplication<TTexture> application = CreateApplication();
        using D3D11Application other = CreateOther(application);
        AssertCountedFrames(sending: other, reading: application);
        AssertCountedFrames(sending: application, reading: other);
    }

    [TestMethod]
    public async Task ASender_IsReceivedByTheSdk()
    {
        string name = SenderNames.Create("to the SDK");
        Task<PeerReceipt> receiving = SpoutPeer.ReceiveAsync(name, 6, Cancellation);
        SendUntil(receiving, name);
        PeerReceipt receipt = await receiving;
        receipt.AssertPictures(Width, Height);
        Assert.AreEqual("from Spout2.NET", receipt.Metadata);
    }

    [TestMethod]
    public async Task ASenderOfTheSdk_IsReceived()
    {
        string name = SenderNames.Create("from the SDK");
        await using SpoutPeer peer = await SpoutPeer.StartSenderAsync(
            name,
            Width,
            Height,
            Cancellation
        );
        ReceiveFive(name);
    }

    private protected abstract TestApplication<TTexture> CreateApplication();

    private static D3D11Application CreateOther(TestApplication<TTexture> application) =>
        D3D11Application.Create(application.Device.Adapter);

    private static SpoutReceiver<T> Receiver<T>(TestApplication<T> application, string name)
        where T : struct =>
        application.Device.CreateReceiver(new SpoutReceiverOptions { SenderName = name });

    // Reads on another thread than it sends, and does both where the application's API is on this one: an OpenGL
    // context stays on its thread.
    private static void AssertCountedFrames<TSending, TReading>(
        TestApplication<TSending> sending,
        TestApplication<TReading> reading
    )
        where TSending : struct
        where TReading : struct
    {
        const int FullWidth = 1920;
        const int FullHeight = 1080;
        const int Reads = 60;
        byte[][] pictures =
        [
            Picture.Draw(2, FullWidth, FullHeight),
            Picture.Draw(1, FullWidth, FullHeight),
        ];
        string name = SenderNames.Create("race");
        using SpoutSender<TSending> sender = sending.Device.CreateSender(name);
        TSending[] sources =
        [
            sending.Draw(2, FullWidth, FullHeight),
            sending.Draw(1, FullWidth, FullHeight),
        ];
        TReading target = reading.CreateTexture(FullWidth, FullHeight);
        Assert.IsTrue(sender.TrySend(sources[1]));
        using SpoutReceiver<TReading> receiver = Receiver(reading, name);
        using CancellationTokenSource done = new();
        if (sending is D3D11Application)
        {
            var other = OtherThread.Start(Send);
            Read();
            other.Join();
        }
        else
        {
            var other = OtherThread.Start(Read);
            Send();
            other.Join();
        }

        void Send()
        {
            while (!done.IsCancellationRequested)
            {
                _ = sender.TrySend(sources[(sender.FramesPublished + 1) % 2]);
            }
        }

        void Read()
        {
            try
            {
                for (int read = 0; read < Reads; )
                {
                    if (!receiver.TryReceive(out SpoutFrame<TReading> frame))
                    {
                        continue;
                    }

                    long number;
                    using (frame)
                    {
                        number = frame.Number.GetValueOrDefault();
                        frame.CopyTo(target);
                    }

                    Assert.IsTrue(
                        reading.Read(target).AsSpan().SequenceEqual(pictures[number % 2]),
                        $"Read {read} of frame {number} is another picture."
                    );
                    read++;
                }
            }
            finally
            {
                done.Cancel();
            }
        }
    }

    // On one thread, for OpenGL's sake.
    private void SendUntil(IAsyncResult received, string name)
    {
        using TestApplication<TTexture> application = CreateApplication();
        using SpoutSender<TTexture> sender = application.Device.CreateSender(name);
        sender.WriteMetadata("from Spout2.NET"u8);
        TTexture texture = application.CreateTexture(Width, Height);
        uint index = 0;
        do
        {
            application.Write(texture, Picture.Draw(++index, Width, Height));
            _ = sender.TrySend(texture);
        } while (!received.AsyncWaitHandle.WaitOne(16));
    }

    private void ReceiveFive(string name)
    {
        using TestApplication<TTexture> application = CreateApplication();
        using SpoutReceiver<TTexture> receiver = Receiver(application, name);
        TTexture target = application.CreateTexture(Width, Height);
        uint last = 0;
        for (int received = 0; received < 5; received++)
        {
            Assert.IsTrue(SpinWait.SpinUntil(() => receiver.HasNewFrame, Waits.Limit));
            receiver.Receive(
                (in frame) =>
                {
                    Assert.IsTrue(frame.IsNew);
                    frame.CopyTo(target);
                }
            );
            byte[] pixels = application.Read(target);
            uint index = Picture.IndexOf(pixels);
            Assert.IsGreaterThan(last, index);
            Assert.AreSequenceEqual(Picture.Draw(index, Width, Height), pixels);
            last = index;
        }

        Span<byte> metadata = stackalloc byte[64];
        Assert.IsTrue(receiver.TryReadMetadata(metadata, out _));
        Assert.IsTrue(metadata.StartsWith("spout peer metadata\0"u8));
    }
}
