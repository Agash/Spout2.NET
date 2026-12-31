namespace Spout2.NET.Tests.Support;

/// <summary>Receiving in tests, where a frame that does not come is a failure.</summary>
internal static class Frames
{
    /// <summary>Receives a frame and looks at it.</summary>
    public static void Receive<TTexture>(
        this SpoutReceiver<TTexture> receiver,
        SpoutFrameHandler<TTexture> look
    )
        where TTexture : struct
    {
        Assert.IsTrue(receiver.TryReceive(out SpoutFrame<TTexture> frame), $"{receiver.State}");
        using (frame)
        {
            look(in frame);
        }
    }

    public static byte[] ReceivePixels<TTexture>(this SpoutReceiver<TTexture> receiver)
        where TTexture : struct
    {
        byte[] pixels = [];
        receiver.Receive(
            (in frame) =>
            {
                pixels = new byte[frame.PixelsLength];
                frame.CopyPixelsTo(pixels);
            }
        );
        return pixels;
    }

    public static SpoutFrameCopy<TTexture> ReceiveCopy<TTexture>(
        this SpoutReceiver<TTexture> receiver
    )
        where TTexture : struct
    {
        Assert.IsTrue(receiver.TryReceive(out SpoutFrame<TTexture> frame), $"{receiver.State}");
        using (frame)
        {
            return frame.Copy();
        }
    }

    /// <summary>Asserts that a frame refuses a call. Assert.Throws takes a closure, which cannot hold one.</summary>
    public static void Refuses<TFrame, TException>(TFrame frame, Action<TFrame> call)
        where TFrame : allows ref struct
        where TException : Exception
    {
        try
        {
            call(frame);
        }
        catch (TException)
        {
            return;
        }

        Assert.Fail($"The frame did not throw {typeof(TException).Name}.");
    }
}
