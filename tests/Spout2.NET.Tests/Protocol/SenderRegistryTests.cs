using Spout2.NET.Protocol;
using Spout2.NET.Tests.Support;

namespace Spout2.NET.Tests.Protocol;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class SenderRegistryTests
{
    [TestMethod]
    public void ANameWhoseSenderIsGone_IsTakenOut()
    {
        string name = SenderNames.Create("crashed");

        // A crash ends the map, and leaves the name.
        using (SharedMemory.CreateOrOpen(name, SenderRecord.Size))
        {
            SenderRegistry.Register(name);
            Assert.IsTrue(SenderRegistry.Contains(name));
        }

        Assert.IsFalse(SenderRegistry.Contains(name));
    }

    [TestMethod]
    public void AName_IsRegisteredOnce()
    {
        string name = SenderNames.Create("once");
        using var map = SharedMemory.CreateOrOpen(name, SenderRecord.Size);
        SenderRegistry.Register(name);
        _ = Assert.ThrowsExactly<SpoutException>(() => SenderRegistry.Register(name));
        SenderRegistry.Release(name);
        Assert.IsFalse(SenderRegistry.Contains(name));
        SenderRegistry.Release(name);
    }

    [TestMethod]
    public void ASenderThatStatesNoSize_IsNotThereYet()
    {
        using FakeSender sender = new("no size", default);
        Assert.IsFalse(SenderRegistry.TryRead(sender.Name, out _));
        sender.Write(new SenderRecord { Width = 1, Height = 1 });
        Assert.IsTrue(SenderRegistry.TryRead(sender.Name, out SenderRecord record));
        Assert.AreEqual(1U, record.Width);
    }
}
