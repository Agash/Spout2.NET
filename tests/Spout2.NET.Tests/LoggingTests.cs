using Microsoft.Extensions.Logging;
using Spout2.NET.Tests.Support;

namespace Spout2.NET.Tests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class LoggingTests
{
    [TestMethod]
    public void ASenderAndAReceiver_LogWhatHappensToThem()
    {
        CapturingLoggerFactory log = new();
        using var application = D3D11Application.Create(
            options: new SpoutDeviceOptions { LoggerFactory = log }
        );
        string name = SenderNames.Create("log");
        SpoutSender<D3D11Texture> sender = application.Device.CreateSender(name);
        using SpoutReceiver<D3D11Texture> receiver = application.Device.CreateReceiver(
            new SpoutReceiverOptions { SenderName = name }
        );
        Assert.IsTrue(sender.TrySend(application.Draw(1, 32, 16)));
        _ = receiver.ReceivePixels();
        Assert.IsTrue(sender.TrySend(application.Draw(2, 64, 16)));
        _ = receiver.ReceivePixels();
        sender.Dispose();
        Assert.IsFalse(receiver.TryReceive(out _));
        Assert.IsFalse(receiver.TryReceive(out _));

        Assert.Contains(TestAdapters.Default.Name, log.Single(1).Message);
        (int EventId, string Text)[] expected =
        [
            (10, "32x16"),
            (11, "64x16"),
            (15, "2 frames"),
            (30, "32x16"),
            (31, "64x16"),
            (32, name),
        ];
        foreach ((int eventId, string text) in expected)
        {
            LogEntry entry = log.Single(eventId);
            Assert.Contains(name, entry.Message);
            Assert.Contains(text, entry.Message);
        }

        Assert.DoesNotContain(static entry => entry.Level >= LogLevel.Warning, log.Entries);
    }
}
