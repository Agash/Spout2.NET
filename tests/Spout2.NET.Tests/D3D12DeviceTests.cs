using Spout2.NET.Native;
using Spout2.NET.Tests.Support;

namespace Spout2.NET.Tests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class D3D12DeviceTests
{
    private const int Width = 80;
    private const int Height = 45;

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ShaderWritable_DecidesWhetherComputeWritesTheSharedTexture(bool shaderWritable)
    {
        using var application = D3D12Application.Create();
        using SpoutSender<D3D12Texture> sender = application.Device.CreateSender(
            SenderNames.Create("compute"),
            new SpoutSenderOptions { ShaderWritable = shaderWritable }
        );
        Assert.IsTrue(
            sender.TryBeginFrame(
                Width,
                Height,
                SpoutFormat.Bgra8Unorm,
                out SpoutSenderFrame<D3D12Texture> frame
            )
        );
        using (frame)
        {
            unsafe
            {
                D3D12_RESOURCE_DESC description = new ComPtr<ID3D12Resource>(
                    frame.Texture.NativePointer
                ).Object.GetDesc();
                Assert.AreEqual(
                    shaderWritable,
                    description.Flags.HasFlag(
                        D3D12_RESOURCE_FLAGS.D3D12_RESOURCE_FLAG_ALLOW_UNORDERED_ACCESS
                    )
                );
            }
        }
    }

    [TestMethod]
    public void AFrame_IsReadInPlace_OnEveryAdapter()
    {
        foreach (SpoutAdapter adapter in SpoutAdapter.GetAll())
        {
            using var sending = D3D11Application.Create(adapter);
            using var reading = D3D12Application.Create(adapter);
            string name = SenderNames.Create("adapters");
            using SpoutSender<D3D11Texture> sender = sending.Device.CreateSender(name);
            Assert.IsTrue(sender.TrySend(sending.Draw(3, Width, Height)));
            using SpoutReceiver<D3D12Texture> receiver = reading.Device.CreateReceiver(
                new SpoutReceiverOptions { SenderName = name }
            );
            receiver.Receive(
                (in frame) =>
                    Assert.AreSequenceEqual(
                        Picture.Draw(3, Width, Height),
                        reading.Read(frame.Texture),
                        adapter.Name
                    )
            );
        }
    }

    [TestMethod]
    public void FromDevice_WithoutADeviceOrAQueue_IsRefused()
    {
        using var application = D3D12Application.Create();
        _ = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            unsafe(SpoutD3D12Device.FromDevice(0, application.QueuePointer))
        );
        _ = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            unsafe(SpoutD3D12Device.FromDevice(application.DevicePointer, 0))
        );
    }
}
