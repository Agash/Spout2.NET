using Spout2.NET.Tests.Support;

namespace Spout2.NET.Tests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class D3D11DeviceTests
{
    [TestMethod]
    public void FromDevice_ADeviceOfTheApplication_SharesIt()
    {
        using var created = SpoutD3D11Device.Create(TestAdapters.Default);
        using (
            SpoutD3D11Device wrapped = unsafe(SpoutD3D11Device.FromDevice(created.NativePointer))
        )
        {
            Assert.AreEqual(created.NativePointer, wrapped.NativePointer);
            Assert.AreEqual(TestAdapters.Default, wrapped.Adapter);
        }

        // The application still has it.
        using SpoutSender<D3D11Texture> sender = created.CreateSender(SenderNames.Create("wrap"));
        Assert.IsTrue(sender.TrySendPixels(new byte[4], 1, 1, SpoutFormat.Bgra8Unorm));
        _ = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            unsafe(SpoutD3D11Device.FromDevice(0))
        );
    }

    [TestMethod]
    public void Create_ForAnAdapterThatIsGone_IsRefused() =>
        _ = Assert.ThrowsExactly<SpoutException>(() =>
            SpoutD3D11Device.Create(new SpoutAdapter(long.MaxValue, "Gone", IsSoftware: false))
        );
}
