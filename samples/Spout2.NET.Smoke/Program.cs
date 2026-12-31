// A sender and a receiver in one program, which CI publishes with Native AOT and runs. It fails with exit code 1.
using System.Globalization;
using System.Runtime.Versioning;
using Spout2.NET;

[assembly: SupportedOSPlatform("windows10.0.17134")]

using var device = SpoutD3D11Device.Create();
Console.WriteLine($"Device: {device.Adapter.Name}");

using SpoutSender<D3D11Texture> sender = device.CreateSender(
    string.Create(CultureInfo.InvariantCulture, $"Smoke {Environment.ProcessId}")
);
sender.WriteMetadata("smoke"u8);
byte[] picture = [.. Enumerable.Range(0, 64 * 32 * 4).Select(static index => (byte)(index * 7))];
if (!sender.TrySendPixels(picture, 64, 32, SpoutFormat.Bgra8Unorm))
{
    return Fail("The shared texture is busy.");
}

if (SpoutSenders.Find(sender.Name) != sender.Info)
{
    return Fail("The sender is not listed.");
}

using SpoutReceiver<D3D11Texture> receiver = device.CreateReceiver(
    new SpoutReceiverOptions { SenderName = sender.Name }
);
if (!receiver.TryReceive(out SpoutFrame<D3D11Texture> frame))
{
    return Fail($"There is no frame: {receiver.State}.");
}

using (frame)
{
    byte[] received = new byte[frame.PixelsLength];
    frame.CopyPixelsTo(received);
    if (frame is not { Width: 64, Height: 32, Number: 1, IsNew: true })
    {
        return Fail(
            string.Create(
                CultureInfo.InvariantCulture,
                $"Frame {frame.Number} is {frame.Width}x{frame.Height}."
            )
        );
    }

    if (!received.AsSpan().SequenceEqual(picture))
    {
        return Fail("The picture is another.");
    }
}

Span<byte> metadata = stackalloc byte[8];
if (!receiver.TryReadMetadata(metadata, out _) || !metadata.StartsWith("smoke\0"u8))
{
    return Fail("The metadata is another.");
}

Console.WriteLine($"Received a frame of \"{sender.Name}\".");
return 0;

static int Fail(string reason)
{
    Console.Error.WriteLine(reason);
    return 1;
}
