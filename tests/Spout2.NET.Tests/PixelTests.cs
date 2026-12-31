using System.Globalization;
using System.Runtime.InteropServices;
using Spout2.NET.Tests.Support;

namespace Spout2.NET.Tests;

/// <summary>Frames to and from CPU memory.</summary>
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class PixelTests
{
    private const int Width = 40;
    private const int Height = 24;

    [TestMethod]
    [DataRow(SpoutFormat.Bgra8Unorm)]
    [DataRow(SpoutFormat.Bgra8UnormSrgb)]
    [DataRow(SpoutFormat.Bgrx8Unorm)]
    [DataRow(SpoutFormat.Rgba8Unorm)]
    [DataRow(SpoutFormat.Rgba8UnormSrgb)]
    [DataRow(SpoutFormat.Rgb10A2Unorm)]
    [DataRow(SpoutFormat.Rgba16Unorm)]
    [DataRow(SpoutFormat.Rgba16Float)]
    [DataRow(SpoutFormat.Rgba32Float)]
    public void EveryFormat_ArrivesAsItWasSent(SpoutFormat format)
    {
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> sender = application.Device.CreateSender(
            SenderNames.Create($"{format}")
        );
        using SpoutReceiver<D3D11Texture> receiver = Receiver(application, sender);
        byte[] pixels = Draw(format);
        Assert.IsTrue(sender.TrySendPixels(pixels, Width, Height, format));
        Assert.AreEqual(format, Listed.Sender(sender.Name).Format);
        receiver.Receive((in frame) => Assert.AreEqual(format, frame.Format));
        Assert.AreSequenceEqual(pixels, receiver.ReceivePixels());

        // And from a texture of the format.
        D3D11Texture texture = application.CreateTexture(Width, Height, format);
        application.Write(texture, pixels);
        Assert.IsTrue(sender.TrySend(texture));
        Assert.AreSequenceEqual(pixels, receiver.ReceivePixels());
    }

    [TestMethod]
    public void RowsWithPadding_KeepTheirPlace()
    {
        const int Row = Width * 4;
        const int SendStride = Row + 12;
        const int ReadStride = Row + 64;
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> sender = application.Device.CreateSender(
            SenderNames.Create("stride")
        );
        byte[] picture = Picture.Draw(1, Width, Height);

        // The last Row has no padding.
        byte[] padded = new byte[(SendStride * (Height - 1)) + Row];
        for (int y = 0; y < Height; y++)
        {
            picture.AsSpan(y * Row, Row).CopyTo(padded.AsSpan(y * SendStride));
        }

        Assert.IsTrue(
            sender.TrySendPixels(padded, Width, Height, SpoutFormat.Bgra8Unorm, SendStride)
        );
        using SpoutReceiver<D3D11Texture> receiver = Receiver(application, sender);
        byte[] read = new byte[(ReadStride * (Height - 1)) + Row];
        read.AsSpan().Fill(0xEE);
        receiver.Receive((in frame) => frame.CopyPixelsTo(read, ReadStride));
        for (int y = 0; y < Height; y++)
        {
            Assert.AreSequenceEqual(
                picture.AsSpan(y * Row, Row).ToArray(),
                read.AsSpan(y * ReadStride, Row).ToArray(),
                string.Create(CultureInfo.InvariantCulture, $"Row {y}.")
            );
        }

        Assert.IsFalse(
            read.AsSpan(Row, ReadStride - Row).ContainsAnyExcept((byte)0xEE),
            "The padding is the caller's."
        );
    }

    [TestMethod]
    public void MemoryThatDoesNotFit_IsRefused()
    {
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> sender = application.Device.CreateSender(
            SenderNames.Create("short")
        );
        byte[] picture = Picture.Draw(1, Width, Height);
        _ = Assert.ThrowsExactly<ArgumentException>(() =>
            sender.TrySendPixels(picture.AsSpan(1), Width, Height, SpoutFormat.Bgra8Unorm)
        );
        _ = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            sender.TrySendPixels(picture, Width, Height, SpoutFormat.Bgra8Unorm, (Width * 4) - 1)
        );
        _ = Assert.ThrowsExactly<ArgumentException>(() =>
            sender.TrySendPixels(picture, Width, Height, (SpoutFormat)61)
        );
        Assert.IsNull(sender.Info);

        Assert.IsTrue(sender.TrySendPixels(picture, Width, Height, SpoutFormat.Bgra8Unorm));
        using SpoutReceiver<D3D11Texture> receiver = Receiver(application, sender);
        receiver.Receive(
            (in frame) =>
                Frames.Refuses<SpoutFrame<D3D11Texture>, ArgumentException>(frame, static taken =>
                    taken.CopyPixelsTo(new byte[taken.PixelsLength - 1])
                )
        );
    }

    [TestMethod]
    public void CopyTo_ATextureOfAnotherFormat_IsRefused()
    {
        using var application = D3D11Application.Create();
        using SpoutSender<D3D11Texture> sender = application.Device.CreateSender(
            SenderNames.Create("format")
        );
        Assert.IsTrue(sender.TrySend(application.Draw(1, Width, Height)));

        // Direct3D ignores such a copy without a word.
        D3D11Texture other = application.CreateTexture(Width, Height, SpoutFormat.Rgba8Unorm);
        D3D11Texture sameFamily = application.CreateTexture(
            Width,
            Height,
            SpoutFormat.Bgra8UnormSrgb
        );
        using SpoutReceiver<D3D11Texture> receiver = Receiver(application, sender);
        receiver.Receive(
            (in frame) =>
            {
                Frames.Refuses<SpoutFrame<D3D11Texture>, ArgumentException>(frame, taken =>
                    taken.CopyTo(other)
                );
                frame.CopyTo(sameFamily);
            }
        );
        Assert.AreSequenceEqual(Picture.Draw(1, Width, Height), application.Read(sameFamily));
    }

    private static SpoutReceiver<D3D11Texture> Receiver(
        D3D11Application application,
        SpoutSender<D3D11Texture> sender
    ) => application.Device.CreateReceiver(new SpoutReceiverOptions { SenderName = sender.Name });

    // Floating point gets small numbers: a copy need not keep the bits of a NaN.
    private static byte[] Draw(SpoutFormat format)
    {
        const int Samples = Width * Height * 4;
        return format switch
        {
            SpoutFormat.Rgba16Float => ToBytes(
                Enumerable.Range(0, Samples).Select(static i => (Half)(i % 997 / 1024f))
            ),
            SpoutFormat.Rgba32Float => ToBytes(
                Enumerable.Range(0, Samples).Select(static i => i % 4093 / 4096f)
            ),
            SpoutFormat.Rgba16Unorm => ToBytes(
                Enumerable.Range(0, Samples).Select(static i => (ushort)(i * 77))
            ),
            _ => Picture.Draw(1, Width, Height),
        };
    }

    private static byte[] ToBytes<T>(IEnumerable<T> values)
        where T : unmanaged =>
        // SAFETY: the values are numbers, without padding.
        unsafe(MemoryMarshal.AsBytes<T>(values.ToArray())).ToArray();
}
