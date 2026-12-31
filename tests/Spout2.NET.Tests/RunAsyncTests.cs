using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Spout2.NET.Protocol;
using Spout2.NET.Tests.Support;

namespace Spout2.NET.Tests;

/// <summary>Frames handed to a handler as they come.</summary>
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class RunAsyncTests(TestContext context)
{
    private const int Width = 32;
    private const int Height = 16;

    // Longer than a test waits, so what comes sooner did not come from this.
    private static readonly TimeSpan _never = TimeSpan.FromMinutes(5);

    private CancellationToken Cancellation => context.CancellationToken;

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, true)]
    [DataRow(false, true)]
    public async Task EveryFrame_IsHandedOverOnce(bool signals, bool waits)
    {
        using var application = D3D11Application.Create();
        string name = SenderNames.Create("run");
        using SpoutSender<D3D11Texture> sender = application.Device.CreateSender(
            name,
            new SpoutSenderOptions { SignalFrameSync = signals }
        );
        D3D11Texture texture = application.Draw(1, Width, Height);
        Assert.IsTrue(sender.TrySend(texture));

        // One that waits for the signal of a sender without one has to look for frames itself.
        using SpoutReceiver<D3D11Texture> receiver = application.Device.CreateReceiver(
            new SpoutReceiverOptions
            {
                SenderName = name,
                WaitForFrameSync = waits,
                PollInterval = signals ? _never : TimeSpan.FromMilliseconds(1),
                ReconnectInterval = _never,
            }
        );
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        var frames = Channel.CreateUnbounded<uint>();
        Task running = receiver.RunAsync(
            (in frame) =>
                _ = frames.Writer.TryWrite(Picture.IndexOf(application.Read(frame.Texture))),
            stopping.Token
        );
        Assert.AreEqual(1U, await NextAsync(frames));
        for (uint index = 2; index <= 10; index++)
        {
            application.Write(texture, Picture.Draw(index, Width, Height));
            Assert.IsTrue(sender.TrySend(texture));
            Assert.AreEqual(index, await NextAsync(frames));
        }

        await stopping.CancelAsync();
        _ = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            running.Within(Cancellation)
        );
        Assert.IsFalse(frames.Reader.TryRead(out uint repeated), $"{repeated}");
    }

    [TestMethod]
    public async Task ASenderThatComesLater_IsFound()
    {
        using var application = D3D11Application.Create();
        string name = SenderNames.Create("later");
        using SpoutReceiver<D3D11Texture> receiver = application.Device.CreateReceiver(
            new SpoutReceiverOptions
            {
                SenderName = name,
                ReconnectInterval = TimeSpan.FromMilliseconds(5),
            }
        );
        TaskCompletionSource<bool> found = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _ = receiver.RunAsync(
            (in frame) => _ = found.TrySetResult(frame.SenderChanged),
            Cancellation
        );
        using SpoutSender<D3D11Texture> sender = application.Device.CreateSender(name);
        Assert.IsTrue(sender.TrySend(application.Draw(1, Width, Height)));
        Assert.IsTrue(await found.Task.Within(Cancellation));
    }

    [TestMethod]
    public async Task ASenderThatDoesNotCount_IsHandedOverAtTheIntervalForIt()
    {
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> source = application.Device.CreateSender(
            SenderNames.Create("source")
        );
        Assert.IsTrue(source.TrySend(application.Draw(1, Width, Height)));

        // The same texture under another name, which nobody counts for.
        using FakeSender sender = new(
            "uncounted",
            new SenderRecord
            {
                SharedHandle = (uint)Listed.Sender(source.Name).SharedHandle.GetValueOrDefault(),
                Width = Width,
                Height = Height,
                Format = (uint)SpoutFormat.Bgra8Unorm,
            }
        );
        using SpoutReceiver<D3D11Texture> receiver = application.Device.CreateReceiver(
            new SpoutReceiverOptions
            {
                SenderName = sender.Name,
                UncountedFrameInterval = TimeSpan.FromMilliseconds(20),
            }
        );
        List<TimeSpan> times = [];
        TaskCompletionSource enough = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _ = receiver.RunAsync(
            (in frame) =>
            {
                times.Add(frame.ObservedAt);
                if (times.Count == 6)
                {
                    enough.SetResult();
                }
            },
            Cancellation
        );
        await enough.Task.Within(Cancellation);
        receiver.Dispose();
        Assert.IsGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(95), times[5] - times[0]);
    }

    [TestMethod]
    public async Task AnExceptionOfTheHandler_EndsTheRun_AndAnotherCanStart()
    {
        CapturingLoggerFactory log = new();
        using var application = D3D11Application.Create(
            options: new SpoutDeviceOptions { LoggerFactory = log }
        );
        using SpoutSender<D3D11Texture> sender = application.Device.CreateSender(
            SenderNames.Create("fault")
        );
        Assert.IsTrue(sender.TrySend(application.Draw(1, Width, Height)));
        using SpoutReceiver<D3D11Texture> receiver = application.Device.CreateReceiver(
            new SpoutReceiverOptions { SenderName = sender.Name }
        );
        InvalidDataException thrown = new("The handler's.");
        Task running = receiver.RunAsync((in _) => throw thrown, Cancellation);
        Assert.AreSame(
            thrown,
            await Assert.ThrowsExactlyAsync<InvalidDataException>(() =>
                running.Within(Cancellation)
            )
        );
        Assert.AreEqual((LogLevel.Error, thrown), (log.Single(39).Level, log.Single(39).Exception));

        // The frame was given back, and is no news to the receiver.
        TaskCompletionSource second = new(TaskCreationOptions.RunContinuationsAsynchronously);
        running = receiver.RunAsync((in _) => second.TrySetResult(), Cancellation);
        _ = Assert.ThrowsExactly<InvalidOperationException>(() =>
        {
            _ = receiver.RunAsync(static (in _) => { }, Cancellation);
        });
        Assert.IsTrue(sender.TrySend(application.Draw(2, Width, Height)));
        await second.Task.Within(Cancellation);
        receiver.Dispose();
        _ = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            running.Within(Cancellation)
        );
    }

    [TestMethod]
    public async Task Dispose_WaitsForTheHandler()
    {
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> sender = application.Device.CreateSender(
            SenderNames.Create("dispose")
        );
        Assert.IsTrue(sender.TrySend(application.Draw(1, Width, Height)));
        SpoutReceiver<D3D11Texture> receiver = application.Device.CreateReceiver(
            new SpoutReceiverOptions { SenderName = sender.Name }
        );
        using ManualResetEventSlim go = new();
        TaskCompletionSource inside = new(TaskCreationOptions.RunContinuationsAsynchronously);
        bool finished = false;
        Task running = receiver.RunAsync(
            (in frame) =>
            {
                inside.SetResult();
                go.Wait(Cancellation);
                _ = application.Read(frame.Texture);
                finished = true;
            },
            CancellationToken.None
        );
        await inside.Task.Within(Cancellation);
        var disposing = OtherThread.Start(receiver.Dispose);
        go.Set();
        disposing.Join();
        Assert.IsTrue(finished);
        _ = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            running.Within(Cancellation)
        );
    }

    private Task<uint> NextAsync(Channel<uint> frames) =>
        frames.Reader.ReadAsync(Cancellation).AsTask().Within(Cancellation);
}
