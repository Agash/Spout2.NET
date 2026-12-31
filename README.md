# Spout2.NET

[![NuGet](https://img.shields.io/nuget/v/Spout2.NET.svg)](https://www.nuget.org/packages/Spout2.NET)
[![build](https://github.com/Agash/Spout2.NET/actions/workflows/build.yml/badge.svg)](https://github.com/Agash/Spout2.NET/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

[Spout](https://spout.zeal.co) for .NET 11: share video frames between Windows applications in real time
as GPU textures, from Direct3D 11, Direct3D 12 and OpenGL. Frames published here appear in OBS, Resolume,
TouchDesigner and every other Spout 2 application, and theirs can be received here.

It implements the Spout protocol in C#: the registry of senders, texture sharing, the access lock, frame
counting, frame sync, the data beside the frames, and the frames in memory of Spout 2.006 senders. It is
tested byte-exact in both directions against the Spout SDK running in a separate process.

- Native AOT compatible, with no native dependencies.
- A received frame is the sender's own texture, opened on your device, so receiving costs no copy.
- Zero-copy sending: render straight into the shared texture.
- Direct3D 12 and OpenGL textures come and go as such, on your queue and in your context.

> **Alpha.** Expect breaking changes before 1.0.

## Requirements

- Windows 10 version 1803 or later, and a Direct3D 11 GPU or Windows' software rasterizer.
- For OpenGL, a driver with `WGL_NV_DX_interop2`, as NVIDIA's, AMD's and Intel's have.
- .NET 11.

## Install

```sh
dotnet add package Spout2.NET
```

## Devices

Spout shares textures between devices on one GPU. Senders and receivers belong to a device, which decides the
type of their textures:

```csharp
// Direct3D 11: the application's ID3D11Device, or one of its own on the default GPU.
using SpoutD3D11Device device = unsafe(SpoutD3D11Device.FromDevice(d3d11Device));
using SpoutD3D11Device device = SpoutD3D11Device.Create();

// Direct3D 12: the application's ID3D12Device, and the ID3D12CommandQueue to copy on.
using SpoutD3D12Device device = unsafe(SpoutD3D12Device.FromDevice(d3d12Device, queue));

// OpenGL: the context that is current on this thread, which the device is used on.
using SpoutOpenGLDevice device = SpoutOpenGLDevice.FromCurrentContext();
```

| Device | Texture |
| --- | --- |
| `SpoutD3D11Device` | `D3D11Texture`, an `ID3D11Texture2D*` |
| `SpoutD3D12Device` | `D3D12Texture`, an `ID3D12Resource*` and the state it is in |
| `SpoutOpenGLDevice` | `OpenGLTexture`, a texture name, its target, and whether its first row is the top |

`SpoutAdapter.GetAll()` lists the GPUs, and `senderInfo.FindAdapter()` tells the one a sender is on;
`SpoutD3D11Device.Create` takes either.

`SpoutDeviceOptions` has the `ILoggerFactory` the senders and receivers log through and the `TimeProvider` they
measure with. With dependency injection, `services.AddSpout()` registers a `SpoutD3D11Device` that uses the
container's.

## Send

```csharp
using SpoutSender<D3D11Texture> sender = device.CreateSender("My Output");

// Copy a texture on the GPU:
sender.TrySend(unsafe(new D3D11Texture(texture)));

// Or a frame in CPU memory, with the top row first:
sender.TrySendPixels(pixels, 1920, 1080, SpoutFormat.Bgra8Unorm);

// Or render into the shared texture, with no copy:
if (sender.TryBeginFrame(1920, 1080, SpoutFormat.Bgra8Unorm, out SpoutSenderFrame<D3D11Texture> frame))
{
    using (frame)
    {
        Render(frame.Texture);
        frame.Publish();
    }
}
```

They return false when a receiver holds the shared texture for longer than Spout's 67 ms; the frame is dropped.

The sender is listed from its first frame until it is disposed. In OBS, add a **Spout2 Capture** source and
choose "My Output".

`SpoutSenderOptions.ShaderWritable` makes the shared texture one that compute shaders write to.
`SignalFrameSync` signals each frame to receivers that wait for it. `WriteMetadata` publishes data beside the
frames.

OpenGL's first row is the bottom of the image and Direct3D's the top, so copies turn OpenGL textures over, as
the Spout SDK does. Set `IsTopDown` on a texture whose first row is the top. The shared texture itself is always
top-down, which matters when you render into it.

## Receive

`SpoutFrame<TTexture>` is the sender's texture under Spout's lock, valid until it is disposed. Use it in place
(`Texture`), copy it (`CopyTo`, `CopyPixelsTo`), or keep a copy (`Copy`):

```csharp
using SpoutReceiver<D3D12Texture> receiver = device.CreateReceiver(new() { SenderName = "OBS" });

await receiver.RunAsync((in frame) =>
{
    frame.CopyTo(encoderInput); // on the GPU
    Console.WriteLine($"#{frame.Number} {frame.Width}x{frame.Height} {frame.Format}");
}, cancellationToken);
```

`RunAsync` hands over each new frame on a thread of its own and follows the sender when it starts, stops or
changes its size. Without a `SenderName` it follows the active sender. For a loop of your own, and for OpenGL,
`TryReceive` takes the current frame:

```csharp
if (receiver.HasNewFrame && receiver.TryReceive(out SpoutFrame<D3D11Texture> frame))
{
    using (frame)
    {
        SpoutFrameCopy<D3D11Texture> kept = frame.Copy(); // a texture of the receiver's; dispose it when done
    }
}
```

`State` says why there is no frame: no sender, or one on another GPU. `TryReadMetadata` reads the data the
sender publishes. `CopyPixelsTo` waits for the GPU, so frames for an encoder or a renderer are better off with
`CopyTo`.

The lock belongs to the thread that took the frame: dispose a frame on that thread, and never hold it across an
`await`.

Spout's lock orders the CPU's work and not the GPU's. Spout2.NET waits for the GPU's work on a shared texture
before it gives the lock back, its own copies and what you submitted while you held the frame, so a frame
carries the picture its number stands for. Senders that do not wait, like the SDK's, can still hand over the
picture before.

## Senders

```csharp
foreach (SpoutSenderInfo sender in SpoutSenders.GetAll())
{
    Console.WriteLine($"{sender.Name} {sender.Width}x{sender.Height} {sender.Format} {sender.ExecutablePath}");
}

SpoutSenderInfo? active = SpoutSenders.GetActive();
SpoutSenders.TrySetActive("My Output");

await foreach (var senders in SpoutSenders.WatchAsync(TimeSpan.FromSeconds(1), cancellationToken: cancellationToken))
{
    Show(senders); // each time a sender starts, stops or changes
}
```

## Coming from the Spout SDK

| Spout SDK | Spout2.NET |
| --- | --- |
| `spoutDX`, `spoutDX12`, `Spout` | `SpoutD3D11Device`, `SpoutD3D12Device`, `SpoutOpenGLDevice` |
| `SetSenderName`, `SendTexture`, `SendImage` | `CreateSender`, `TrySend`, `TrySendPixels` |
| Rendering into the sender's shared texture | `TryBeginFrame`, `SpoutSenderFrame.Publish` |
| `SetReceiverName`, `ReceiveTexture`, `ReceiveImage` | `CreateReceiver`, `TryReceive` or `RunAsync`, `CopyPixelsTo` |
| `IsUpdated` | `SpoutFrame.SenderChanged` |
| `IsFrameNew`, `GetSenderFrame` | `SpoutFrame.IsNew`, `Number` |
| `GetSenderFps` | `SpoutReceiver.SenderFramesPerSecond` |
| `SetFrameSync`, `WaitFrameSync` | `SpoutSenderOptions.SignalFrameSync`, `SpoutReceiverOptions.WaitForFrameSync` |
| `WriteMemoryBuffer`, `ReadMemoryBuffer` | `WriteMetadata`, `TryReadMetadata` |
| `GetSenderCount`, `GetSender`, `GetSenderInfo` | `SpoutSenders.GetAll`, `Find` |
| `GetActiveSender`, `SetActiveSender` | `SpoutSenders.GetActive`, `TrySetActive` |
| `GetSenderAdapter` | `SpoutSenderInfo.FindAdapter` |

Spout2.NET always counts frames, whatever Spout Settings says.

## Building from source

```sh
git clone --recursive https://github.com/Agash/Spout2.NET
cd Spout2.NET
dotnet build Spout2.NET.slnx
dotnet run eng/BuildSpoutPeer.cs
dotnet test --solution Spout2.NET.slnx
```

The interop tests run the Spout SDK in `external/Spout2`, which `BuildSpoutPeer.cs` compiles with Visual
Studio's C++ tools; nothing from it ships. See [CONTRIBUTING.md](CONTRIBUTING.md).

## License

MIT. See [LICENSE](LICENSE) and [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
