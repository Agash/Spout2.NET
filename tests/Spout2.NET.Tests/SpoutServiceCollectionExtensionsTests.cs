using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Spout2.NET.Tests.Support;

namespace Spout2.NET.Tests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class SpoutServiceCollectionExtensionsTests
{
    [TestMethod]
    public void AddSpout_RegistersADeviceOnTheApplicationsServices()
    {
        ManualTime time = new();
        using CapturingLoggerFactory log = new();
        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<TimeProvider>(time)
            .AddSingleton<ILoggerFactory>(log)
            .AddSpout(TestAdapters.Default)
            .BuildServiceProvider();
        SpoutD3D11Device device = provider.GetRequiredService<SpoutD3D11Device>();
        Assert.AreSame(device, provider.GetRequiredService<SpoutD3D11Device>());
        Assert.AreEqual(TestAdapters.Default, device.Adapter);
        Assert.IsNotEmpty(log.Entries);

        using SpoutSender<D3D11Texture> sender = device.CreateSender(SenderNames.Create("DI"));
        Assert.IsTrue(sender.TrySendPixels(new byte[4], 1, 1, SpoutFormat.Bgra8Unorm));
        using SpoutReceiver<D3D11Texture> receiver = device.CreateReceiver(
            new SpoutReceiverOptions { SenderName = sender.Name }
        );
        receiver.Receive((in frame) => Assert.AreEqual(TimeSpan.FromSeconds(1), frame.ObservedAt));
    }
}
