using Spout2.NET.Protocol;
using Spout2.NET.Tests.Support;

namespace Spout2.NET.Tests.Protocol;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class SharedMemoryTests
{
    [TestMethod]
    public void AMap_IsThereWhileSomebodyHoldsIt()
    {
        string name = SenderNames.Create("map");
        Assert.IsFalse(SharedMemoryView.Exists(name));
        Assert.IsFalse(IsOpen(name, 4));
        using (var map = SharedMemory.CreateOrOpen(name, 64))
        {
            using (SharedMemory.Lock held = map.Acquire())
            {
                "spot"u8.CopyTo(held.Bytes);
            }

            Assert.IsTrue(SharedMemoryView.Exists(name));
            using (var view = SharedMemoryView.Open(name, 4))
            {
                Assert.IsTrue(view.Bytes.SequenceEqual("spot"u8));
            }

            Assert.IsFalse(IsOpen(name, 1 << 20), "The map is smaller.");
        }

        Assert.IsFalse(SharedMemoryView.Exists(name));
    }

    [TestMethod]
    public void TheGuard_KeepsOthersOut()
    {
        string name = SenderNames.Create("guard");
        using var map = SharedMemory.CreateOrOpen(name, 64);
        using SharedMemory.Lock held = map.Acquire();
        OtherThread.Run(() =>
        {
            Assert.IsFalse(IsOpen(name, 4));
            using SharedMemory.Lock refused = map.Acquire();
            Assert.IsFalse(refused.IsHeld);
        });
    }

    [TestMethod]
    public void AGuardLeftByAProgramThatDied_IsTaken()
    {
        string name = SenderNames.Create("left");
        using var map = SharedMemory.CreateOrOpen(name, 64);
        using Mutex guard = new(initiallyOwned: false, SharedMemory.GuardName(name));
        OtherThread.Run(() => guard.WaitOne());
        Assert.IsTrue(IsOpen(name, 4));
        OtherThread.Run(() => guard.WaitOne());
        using SharedMemory.Lock held = map.Acquire();
        Assert.IsTrue(held.IsHeld);
    }

    private static bool IsOpen(string name, int length)
    {
        using var view = SharedMemoryView.Open(name, length);
        return view.IsOpen;
    }
}
