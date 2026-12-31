using System.Collections.Immutable;
using Spout2.NET.Tests.Support;

namespace Spout2.NET.Tests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class SpoutSendersTests(TestContext context)
{
    [TestMethod]
    public void GetAll_ListsTheSendersInTheRegistrysOrder()
    {
        using var application = D3D11Application.Create();
        string prefix = SenderNames.Create("order");
        using SpoutSender<D3D11Texture> last = application.Device.CreateSender(prefix + " b");
        using SpoutSender<D3D11Texture> first = application.Device.CreateSender(prefix + " a");
        Send(last);
        Send(first);
        Assert.AreSequenceEqual(
            [first.Name, last.Name],
            SpoutSenders
                .GetAll()
                .Select(static sender => sender.Name)
                .Where(name => name.StartsWith(prefix, StringComparison.Ordinal))
        );
    }

    [TestMethod]
    public void TheActiveSender_IsTheLatest_UntilOneIsChosen()
    {
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> first = application.Device.CreateSender(
            SenderNames.Create("active 1")
        );
        using SpoutSender<D3D11Texture> second = application.Device.CreateSender(
            SenderNames.Create("active 2")
        );
        Send(first);
        Assert.AreEqual(first.Info, SpoutSenders.GetActive());
        Send(second);
        Assert.AreEqual(second.Info, SpoutSenders.GetActive());
        Assert.IsTrue(SpoutSenders.TrySetActive(first.Name));
        Assert.AreEqual(first.Info, SpoutSenders.GetActive());
        Assert.IsFalse(SpoutSenders.TrySetActive(SenderNames.Create("nobody")));
        Assert.AreEqual(first.Info, SpoutSenders.GetActive());
    }

    [TestMethod]
    public async Task TheSdk_FollowsOurActiveSender()
    {
        const int Width = 96;
        const int Height = 54;
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> sender = application.Device.CreateSender(
            SenderNames.Create("followed")
        );
        uint index = 1;
        D3D11Texture texture = application.Draw(index, Width, Height);
        Assert.IsTrue(sender.TrySend(texture));
        Task<PeerReceipt> receiving = SpoutPeer.ReceiveAsync(
            name: null,
            4,
            context.CancellationToken
        );
        using PeriodicTimer timer = new(TimeSpan.FromMilliseconds(16), TimeProvider.System);
        while (!receiving.IsCompleted)
        {
            _ = await timer.WaitForNextTickAsync(context.CancellationToken);
            application.Write(texture, Picture.Draw(++index, Width, Height));
            _ = sender.TrySend(texture);
        }

        (await receiving).AssertPictures(Width, Height);
    }

    [TestMethod]
    public async Task ASenderOfTheSdk_IsListedWhileItRuns()
    {
        string name = SenderNames.Create("SDK");
        await using (await SpoutPeer.StartSenderAsync(name, 96, 54, context.CancellationToken))
        {
            SpoutSenderInfo info = Listed.Sender(name);
            Assert.AreEqual(
                (96, 54, SpoutFormat.Bgra8Unorm),
                (info.Width, info.Height, info.Format)
            );
            Assert.EndsWith("spout_peer.exe", info.ExecutablePath ?? string.Empty);
            Assert.IsFalse(info.SharesMemory);
            Assert.Contains(info, SpoutSenders.GetAll());
        }

        Assert.IsNull(SpoutSenders.Find(name));
    }

    [TestMethod]
    public async Task WatchAsync_ReportsTheSendersWhenTheyChange()
    {
        using CancellationTokenSource limit = new(Waits.Limit, TimeProvider.System);
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(
            context.CancellationToken,
            limit.Token
        );
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> sender = application.Device.CreateSender(
            SenderNames.Create("watched")
        );
        await using IAsyncEnumerator<ImmutableArray<SpoutSenderInfo>> changes = SpoutSenders
            .WatchAsync(TimeSpan.FromMilliseconds(5), cancellationToken: stopping.Token)
            .GetAsyncEnumerator(stopping.Token);
        Assert.IsTrue(await changes.MoveNextAsync(), "The first are those there are.");
        Send(sender);
        while (!changes.Current.Any(known => known.Name == sender.Name))
        {
            Assert.IsTrue(await changes.MoveNextAsync());
        }

        sender.Dispose();
        while (changes.Current.Any(known => known.Name == sender.Name))
        {
            Assert.IsTrue(await changes.MoveNextAsync());
        }

        await stopping.CancelAsync();
        _ = await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await changes.MoveNextAsync()
        );
    }

    [TestMethod]
    public void WatchAsync_WithoutAnInterval_IsRefused() =>
        _ = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            SpoutSenders.WatchAsync(TimeSpan.Zero, cancellationToken: context.CancellationToken)
        );

    private static void Send(SpoutSender<D3D11Texture> sender) =>
        Assert.IsTrue(sender.TrySendPixels(new byte[4], 1, 1, SpoutFormat.Bgra8Unorm));
}
