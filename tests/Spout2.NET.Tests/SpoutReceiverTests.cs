using Spout2.NET.Native;
using Spout2.NET.Protocol;
using Spout2.NET.Tests.Support;

namespace Spout2.NET.Tests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class SpoutReceiverTests
{
    private const int Width = 32;
    private const int Height = 16;

    [TestMethod]
    public void TryReceive_TellsNewFramesFromRepeats()
    {
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> sender = Sender(application, "repeat");
        D3D11Texture texture = application.Draw(1, Width, Height);
        Assert.IsTrue(sender.TrySend(texture));
        using SpoutReceiver<D3D11Texture> receiver = Receiver(application, sender.Name);
        Assert.IsTrue(receiver.HasNewFrame);
        receiver.Receive(
            (in frame) =>
            {
                Assert.IsTrue(frame.IsNew);
                Assert.IsTrue(frame.SenderChanged);
                Assert.AreEqual(1, frame.Number);
                Assert.AreEqual(sender.Info, frame.Sender);
            }
        );
        Assert.AreEqual(SpoutReceiverState.Connected, receiver.State);
        Assert.AreEqual(sender.Info, receiver.Sender);

        Assert.IsFalse(receiver.HasNewFrame);
        receiver.Receive(
            (in frame) =>
            {
                Assert.IsFalse(frame.IsNew);
                Assert.IsFalse(frame.SenderChanged);
            }
        );

        Assert.IsTrue(sender.TrySend(texture));
        Assert.IsTrue(receiver.HasNewFrame);
        receiver.Receive(
            (in frame) =>
            {
                Assert.IsTrue(frame.IsNew);
                Assert.AreEqual(2, frame.Number);
            }
        );
    }

    [TestMethod]
    public void WithoutASender_ThereIsNoFrame()
    {
        using var application = D3D11Application.Create();
        using SpoutReceiver<D3D11Texture> receiver = Receiver(
            application,
            SenderNames.Create("absent")
        );
        Assert.IsFalse(receiver.TryReceive(out SpoutFrame<D3D11Texture> frame));
        Assert.AreEqual(SpoutReceiverState.NoSender, receiver.State);
        Assert.IsNull(receiver.Sender);
        Assert.IsNull(receiver.SenderFramesPerSecond);
        frame.Dispose();
        Frames.Refuses<SpoutFrame<D3D11Texture>, InvalidOperationException>(frame, static none =>
            _ = none.Texture
        );
    }

    [TestMethod]
    public void WithoutAName_ItFollowsTheActiveSender()
    {
        using var application = D3D11Application.Create();
        using SpoutReceiver<D3D11Texture> receiver = application.Device.CreateReceiver();
        using SpoutSender<D3D11Texture> first = Sender(application, "follow 1");
        Assert.IsTrue(first.TrySend(application.Draw(1, Width, Height)));
        receiver.Receive((in frame) => Assert.AreEqual(first.Name, frame.Sender.Name));

        using SpoutSender<D3D11Texture> second = Sender(application, "follow 2");
        Assert.IsTrue(second.TrySend(application.Draw(2, Width, Height)));
        receiver.Receive((in frame) => Assert.AreEqual(second.Name, frame.Sender.Name));

        Assert.IsTrue(SpoutSenders.TrySetActive(first.Name));
        receiver.Receive(
            (in frame) =>
            {
                Assert.AreEqual(first.Name, frame.Sender.Name);
                Assert.IsTrue(frame.SenderChanged);
            }
        );
    }

    [TestMethod]
    public void ASenderOnAnotherGpu_IsReportedOnce_AndFoundByItsAdapter()
    {
        (SpoutAdapter first, SpoutAdapter second) = TestAdapters.RequireTwo();
        CapturingLoggerFactory log = new();
        using var sending = D3D11Application.Create(first);
        using var receiving = D3D11Application.Create(
            second,
            new SpoutDeviceOptions { LoggerFactory = log }
        );
        using SpoutSender<D3D11Texture> sender = Sender(sending, "adapter");
        Assert.IsTrue(sender.TrySend(sending.Draw(1, Width, Height)));
        using SpoutReceiver<D3D11Texture> receiver = Receiver(receiving, sender.Name);
        for (int i = 0; i < 3; i++)
        {
            Assert.IsFalse(receiver.TryReceive(out _));
            Assert.AreEqual(SpoutReceiverState.OtherAdapter, receiver.State);
        }

        Assert.Contains(sender.Name, log.Single(33).Message);
        Assert.AreEqual(first, Listed.Sender(sender.Name).FindAdapter());
    }

    [TestMethod]
    public void ATextureWithAKeyedMutex_IsReadUnderIt()
    {
        using var application = D3D11Application.Create();
        D3D11Texture texture = application.CreateTexture(
            Width,
            Height,
            SpoutFormat.Bgra8Unorm,
            D3D11_RESOURCE_MISC_FLAG.D3D11_RESOURCE_MISC_SHARED_KEYEDMUTEX
        );
        ComPtr<ID3D11Texture2D> pointer =
            unsafe(new ComPtr<ID3D11Texture2D>(texture.NativePointer));
        using ComPtr<IDXGIKeyedMutex> mutex = pointer.Query<IDXGIKeyedMutex>();
        using FakeSender sender = new("keyed", RecordOf(pointer, SpoutFormat.Bgra8Unorm));
        using var other = D3D11Application.Create();
        using SpoutReceiver<D3D11Texture> receiver = Receiver(other, sender.Name);
        Assert.AreEqual(0, unsafe(mutex.Object.AcquireSync(0, 1000)).Value);
        Assert.IsFalse(receiver.TryReceive(out _), "The sender is drawing.");
        application.Write(texture, Picture.Draw(5, Width, Height));
        unsafe
        {
            mutex.Object.ReleaseSync(0);
        }

        Assert.AreSequenceEqual(Picture.Draw(5, Width, Height), receiver.ReceivePixels());
    }

    [TestMethod]
    public void AnotherSendersRecord_IsReadForWhatItSays()
    {
        using var application = D3D11Application.Create();
        D3D11Texture texture = application.CreateTexture(
            Width,
            Height,
            SpoutFormat.Bgra8Unorm,
            D3D11_RESOURCE_MISC_FLAG.D3D11_RESOURCE_MISC_SHARED
        );
        application.Write(texture, Picture.Draw(9, Width, Height));
        application.Device.Direct3D.Finish();
        SenderRecord record = RecordOf(
            unsafe(new ComPtr<ID3D11Texture2D>(texture.NativePointer)),
            format: 21
        ) with
        {
            PartnerId = SenderRecord.CpuSharing,
        };
        using FakeSender sender = new("record", record);

        // Such senders copy through CPU memory on their side, and still share a texture.
        SpoutSenderInfo info = Listed.Sender(sender.Name);
        Assert.IsTrue(info.CopiesThroughCpu);
        Assert.IsFalse(info.SharesMemory);
        Assert.AreEqual(SpoutFormat.Bgra8Unorm, info.Format);
        using SpoutReceiver<D3D11Texture> receiver = Receiver(application, sender.Name);
        Assert.AreSequenceEqual(Picture.Draw(9, Width, Height), receiver.ReceivePixels());

        // This one does not count its frames, so any may be new.
        receiver.Receive(
            (in frame) =>
            {
                Assert.IsNull(frame.Number);
                Assert.IsTrue(frame.IsNew);
            }
        );
        Assert.IsTrue(receiver.HasNewFrame);
        Assert.IsNull(receiver.SenderFramesPerSecond);
    }

    [TestMethod]
    public void SenderFramesPerSecond_CountsTheFramesInBetween()
    {
        ManualTime time = new();
        using var application = D3D11Application.Create(
            options: new SpoutDeviceOptions { TimeProvider = time }
        );
        using SpoutSender<D3D11Texture> sender = Sender(application, "rate");
        using SpoutReceiver<D3D11Texture> receiver = Receiver(application, sender.Name);
        D3D11Texture texture = application.Draw(1, Width, Height);
        for (int i = 0; i < 5; i++)
        {
            Assert.IsTrue(sender.TrySend(texture));
            Assert.IsTrue(sender.TrySend(texture));
            _ = receiver.ReceivePixels();
            time.Advance(TimeSpan.FromMilliseconds(40));
        }

        Assert.AreEqual(50, receiver.SenderFramesPerSecond.GetValueOrDefault(), 1e-9);
    }

    [TestMethod]
    public void ObservedAt_IsOnTheDevicesClock()
    {
        ManualTime time = new();
        using var application = D3D11Application.Create(
            options: new SpoutDeviceOptions { TimeProvider = time }
        );
        using SpoutSender<D3D11Texture> sender = Sender(application, "clock");
        Assert.IsTrue(sender.TrySend(application.Draw(1, Width, Height)));
        time.Advance(TimeSpan.FromSeconds(41));
        using SpoutReceiver<D3D11Texture> receiver = Receiver(application, sender.Name);
        using SpoutFrameCopy<D3D11Texture> copy = receiver.ReceiveCopy();
        Assert.AreEqual(TimeSpan.FromSeconds(42), copy.ObservedAt);
    }

    [TestMethod]
    public void AnOpenFrame_HasToEndFirst()
    {
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> sender = Sender(application, "borrowed");
        Assert.IsTrue(sender.TrySend(application.Draw(1, Width, Height)));
        SpoutReceiver<D3D11Texture> receiver = Receiver(application, sender.Name);
        Assert.IsTrue(receiver.TryReceive(out SpoutFrame<D3D11Texture> frame));
        _ = Assert.ThrowsExactly<InvalidOperationException>(() => receiver.TryReceive(out _));
        OtherThread.Run(() =>
            Assert.ThrowsExactly<InvalidOperationException>(() => receiver.End(1))
        );
        frame.Dispose();
        frame.Dispose();
        Frames.Refuses<SpoutFrame<D3D11Texture>, InvalidOperationException>(frame, static ended =>
            _ = ended.Texture
        );

        // An application can hold on to a frame it has ended, and there is another one by then.
        Assert.IsTrue(receiver.TryReceive(out SpoutFrame<D3D11Texture> next));
        frame.Dispose();
        _ = next.Texture;
        receiver.Dispose();
        next.Dispose();
        receiver.Dispose();
        _ = Assert.ThrowsExactly<ObjectDisposedException>(() => receiver.TryReceive(out _));
        _ = Assert.ThrowsExactly<ObjectDisposedException>(() =>
            receiver.TryReadMetadata(new byte[1], out _)
        );

        // The lock was given back.
        OtherThread.Run(() =>
            Assert.IsTrue(sender.TrySendPixels(new byte[4], 1, 1, SpoutFormat.Bgra8Unorm))
        );
    }

    [TestMethod]
    public void Copies_AreOfTheSizeTheFrameHas()
    {
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> sender = Sender(application, "pool");
        using SpoutReceiver<D3D11Texture> receiver = Receiver(application, sender.Name);
        Assert.IsTrue(sender.TrySend(application.Draw(1, Width, Height)));
        SpoutFrameCopy<D3D11Texture> first = receiver.ReceiveCopy();
        D3D11Texture texture = first.Texture;
        first.Dispose();
        using SpoutFrameCopy<D3D11Texture> second = receiver.ReceiveCopy();
        Assert.AreEqual(texture, second.Texture, "The texture is used again.");

        Assert.IsTrue(sender.TrySend(application.Draw(2, Width * 2, Height * 2)));
        using SpoutFrameCopy<D3D11Texture> larger = receiver.ReceiveCopy();
        Assert.AreEqual((Width * 2, Height * 2), (larger.Width, larger.Height));
        Assert.AreSequenceEqual(
            Picture.Draw(2, Width * 2, Height * 2),
            application.Read(larger.Texture)
        );
    }

    [TestMethod]
    public void ACopy_OutlivesTheReceiver()
    {
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> sender = Sender(application, "outlive");
        Assert.IsTrue(sender.TrySend(application.Draw(8, Width, Height)));
        SpoutReceiver<D3D11Texture> receiver = Receiver(application, sender.Name);
        using SpoutFrameCopy<D3D11Texture> copy = receiver.ReceiveCopy();
        receiver.Dispose();
        Assert.AreSequenceEqual(Picture.Draw(8, Width, Height), application.Read(copy.Texture));
    }

    [TestMethod]
    public void AnOptionOutOfRange_IsRefused()
    {
        using var application = D3D11Application.Create();
        SpoutReceiverOptions[] refused =
        [
            new() { PollInterval = TimeSpan.Zero },
            new() { UncountedFrameInterval = TimeSpan.Zero },
            new() { ReconnectInterval = TimeSpan.FromSeconds(-1) },
        ];
        foreach (SpoutReceiverOptions options in refused)
        {
            _ = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
                application.Device.CreateReceiver(options)
            );
        }

        _ = Assert.ThrowsExactly<ArgumentException>(() => Receiver(application, ""));
    }

    private static SpoutSender<D3D11Texture> Sender(D3D11Application application, string purpose) =>
        application.Device.CreateSender(SenderNames.Create(purpose));

    private static SpoutReceiver<D3D11Texture> Receiver(
        D3D11Application application,
        string name
    ) => application.Device.CreateReceiver(new SpoutReceiverOptions { SenderName = name });

    private static SenderRecord RecordOf(ComPtr<ID3D11Texture2D> texture, SpoutFormat format) =>
        RecordOf(texture, (uint)format);

    private static SenderRecord RecordOf(ComPtr<ID3D11Texture2D> texture, uint format)
    {
        using ComPtr<IDXGIResource> resource = texture.Query<IDXGIResource>();
        nint handle;
        unsafe
        {
            resource.Object.GetSharedHandle(&handle);
        }

        return new SenderRecord
        {
            SharedHandle = (uint)handle,
            Width = Width,
            Height = Height,
            Format = format,
        };
    }
}
