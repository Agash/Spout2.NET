using Spout2.NET.Protocol;
using Spout2.NET.Tests.Support;

namespace Spout2.NET.Tests.Protocol;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class FrameCounterTests
{
    [TestMethod]
    public void TheCount_IsTheSendersFrames()
    {
        string name = SenderNames.Create("count");
        using FrameCounter sender = new(name);
        using FrameCounter receiver = new(name);
        Assert.IsNull(receiver.Read(), "Nobody counts yet.");
        sender.Publish();
        sender.Publish();
        Assert.AreEqual(2, receiver.Read());
        Assert.AreEqual(2, receiver.Read(), "Reading counts nothing.");
    }
}
