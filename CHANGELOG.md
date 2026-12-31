# Changelog

## Unreleased

### What to change

| Before | Now |
| --- | --- |
| `SpoutDevice.Create()`, `Create(luid)`, `FromD3D11Device` | `SpoutD3D11Device.Create()`, `Create(adapter)`, `FromDevice` |
| `SpoutDevice.CreateFor(sender)` | `SpoutD3D11Device.Create(sender.FindAdapter())` |
| `SpoutDevice.FromD3D12Device`, `ForOpenGL` | `SpoutD3D12Device.FromDevice`, `SpoutOpenGLDevice.FromCurrentContext` |
| `SpoutDevice.GetAdapters()` | `SpoutAdapter.GetAll()` |
| `new SpoutSender(name, device)`, `new SpoutReceiver(device, options)` | `device.CreateSender(name)`, `device.CreateReceiver(options)` |
| `SpoutFactory` | The registered `SpoutD3D11Device` |
| `sender.Send(texture)`, `SendPixels` | `TrySend`, `TrySendPixels`, false for a dropped frame |
| `flip: false` | `IsTopDown = true` on the `OpenGLTexture` |
| `frame.D3D12Texture`, `frame.OpenGLTexture` | `frame.Texture`, of the device's type |
| `D3D12Texture.Resource`, `D3D12ResourceState.CopyDest` | `NativePointer`, `CopyDestination` |
| `receiver.TryReceive(out frame) == SpoutReceiveResult.Received` | `receiver.TryReceive(out frame)`; `receiver.State` tells why there is none |
| `frame.FrameNumber`, `ObservedAtNanoseconds` | `Number`, `ObservedAt` (a `TimeSpan` on the options' `TimeProvider`) |
| `frame.Retain()`, `SpoutFrameLease` | `frame.Copy()`, `SpoutFrameCopy<TTexture>` |
| `receiver.ReadMetadata(buffer)` | `TryReadMetadata(buffer, out length)` |
| `SpoutSenders.Active`, `TryGet` | `GetActive()`, `Find(name)`, which return the sender or null |

`RunAsync` ends as cancelled when its token is, and with the handler's exception when that throws. The types
that wrap a pointer have `unsafe` constructors.

### Added

- Frames of Spout 2.006 senders that share through CPU memory are received.
- `SpoutReceiver.SenderFramesPerSecond`, `HasNewFrame` and `State`.
- `SpoutSenderInfo` tells whether a sender shares memory, copies through the CPU, or works with OpenGL.

### Fixed

- Receivers see a new sender, or one of a new size, with its first picture; the texture was announced empty.
- Reading pixels from an OpenGL receiver no longer copies through Direct3D while OpenGL has the texture.
- An executable path longer than Spout's field is cut; it was left out.

### Changed

- C# 15's memory safety rules are on: every unsafe operation is marked where it happens.
- The Windows bindings are generated with ClangSharp from the Windows SDK; CsWin32 is gone.
- The scripts are C#; PowerShell is not needed to build the SDK peer.
