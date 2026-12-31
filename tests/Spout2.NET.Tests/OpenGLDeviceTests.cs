using Spout2.NET.Native;
using Spout2.NET.Tests.Support;

namespace Spout2.NET.Tests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class OpenGLDeviceTests
{
    private const int Width = 64;
    private const int Height = 40;

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ACopy_TurnsTheImageOver_WhereTheRowsRunTheOtherWay(bool isTopDown)
    {
        using OpenGLApplication application = new();
        string name = SenderNames.Create("rows");
        using SpoutSender<OpenGLTexture> sender = application.Device.CreateSender(name);
        OpenGLTexture source = application.CreateTexture(Width, Height) with
        {
            IsTopDown = isTopDown,
        };
        byte[] picture = Picture.Draw(6, Width, Height);
        application.Write(source, picture);
        Assert.IsTrue(sender.TrySend(source));

        using SpoutReceiver<OpenGLTexture> receiver = application.Device.CreateReceiver(
            new SpoutReceiverOptions { SenderName = name }
        );
        Assert.AreSequenceEqual(picture, receiver.ReceivePixels());
        OpenGLTexture target = application.CreateTexture(Width, Height) with
        {
            IsTopDown = isTopDown,
        };
        receiver.Receive((in frame) => frame.CopyTo(target));
        Assert.AreSequenceEqual(picture, application.Read(target));
    }

    [TestMethod]
    public void ACopy_LeavesTheScissorTestAndTakesNoNoticeOfIt()
    {
        using OpenGLApplication application = new();
        string name = SenderNames.Create("scissor");
        using SpoutSender<OpenGLTexture> sender = application.Device.CreateSender(name);
        OpenGLTexture source = application.Draw(2, Width, Height);

        // The rectangle is the window's, which is smaller than the frame.
        NativeMethods.glEnable(NativeMethods.GL_SCISSOR_TEST);
        Assert.IsTrue(sender.TrySend(source));
        Assert.AreNotEqual(0, NativeMethods.glIsEnabled(NativeMethods.GL_SCISSOR_TEST));

        using SpoutReceiver<OpenGLTexture> receiver = application.Device.CreateReceiver(
            new SpoutReceiverOptions { SenderName = name }
        );
        Assert.AreSequenceEqual(Picture.Draw(2, Width, Height), receiver.ReceivePixels());
    }

    [TestMethod]
    public void WithoutItsContext_TheDeviceRefuses()
    {
        using OpenGLApplication application = new();
        using SpoutSender<OpenGLTexture> sender = application.Device.CreateSender(
            SenderNames.Create("no context")
        );
        OpenGLTexture texture = application.Draw(1, Width, Height);
        OpenGLContext.ReleaseCurrent();
        try
        {
            _ = Assert.ThrowsExactly<InvalidOperationException>(() => sender.TrySend(texture));
            _ = Assert.ThrowsExactly<InvalidOperationException>(() =>
                SpoutOpenGLDevice.FromCurrentContext()
            );
        }
        finally
        {
            application.Context.MakeCurrent();
        }

        Assert.IsTrue(sender.TrySend(texture));
    }

    [TestMethod]
    public void ASender_SaysThatOpenGLOpensItsTexture()
    {
        using OpenGLApplication application = new();
        using SpoutSender<OpenGLTexture> sender = application.Device.CreateSender(
            SenderNames.Create("interop")
        );
        Assert.IsTrue(sender.TrySend(application.Draw(1, Width, Height)));
        Assert.IsTrue(Listed.Sender(sender.Name).SupportsOpenGLInterop);
    }
}
