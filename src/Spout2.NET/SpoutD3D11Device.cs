#pragma warning disable IDE0380 // The modifier makes the callers vouch for what they pass (see the safety notes); the rule only looks at the body.
using Spout2.NET.Direct3D;
using Spout2.NET.Native;

namespace Spout2.NET;

/// <summary>A Direct3D 11 device: textures are shared as they are.</summary>
/// <remarks>
/// Frames are copied on the device's immediate context from the thread that sends or receives, so the device is
/// switched to Direct3D's multithread protection, which serializes that with the application's own use of the context.
/// </remarks>
public sealed class SpoutD3D11Device : SpoutDevice<D3D11Texture>
{
    private SpoutD3D11Device(D3D11Context direct3D, SpoutDeviceOptions? options)
        : base(direct3D, options) { }

    /// <summary>Gets the <c>ID3D11Device*</c>, valid while this device is.</summary>
    public nint NativePointer => Direct3D.Device.Address;

    /// <summary>Creates a device.</summary>
    /// <param name="adapter">The GPU, or null for the system's default one.</param>
    /// <param name="options">What the device uses of the application.</param>
    /// <returns>The device.</returns>
    /// <exception cref="SpoutException">The GPU is gone.</exception>
    public static SpoutD3D11Device Create(
        SpoutAdapter? adapter = null,
        SpoutDeviceOptions? options = null
    ) => new(D3D11Context.Create(adapter?.Luid), options);

    /// <summary>Uses a device the application already has, so its frames are shared without leaving it.</summary>
    /// <safety>The pointer is a live <c>ID3D11Device*</c>.</safety>
    /// <param name="device">The <c>ID3D11Device*</c>. The instance adds a reference of its own.</param>
    /// <param name="options">What the device uses of the application.</param>
    /// <returns>The device.</returns>
    public static unsafe SpoutD3D11Device FromDevice(
        nint device,
        SpoutDeviceOptions? options = null
    )
    {
        ArgumentOutOfRangeException.ThrowIfZero(device);

        // SAFETY: the caller's promise; the reference is the context's own.
        ComPtr<ID3D11Device> own = unsafe(new ComPtr<ID3D11Device>(device)).Share();
        return new SpoutD3D11Device(new D3D11Context(own), options);
    }

    internal override TextureView<D3D11Texture> View(
        ComPtr<ID3D11Texture2D> texture,
        nint sharedHandle
    ) => new D3D11View(texture);

    internal override FrameShape Describe(D3D11Texture texture, string parameter) =>
        Direct3D.Describe(texture, parameter);

    // SAFETY: both were described, or are the library's own.
    internal override void Copy(D3D11Texture source, D3D11Texture destination) =>
        Direct3D.Copy(
            unsafe(new ComPtr<ID3D11Texture2D>(source.NativePointer)),
            unsafe(new ComPtr<ID3D11Texture2D>(destination.NativePointer))
        );

    internal override void Finish(TextureView<D3D11Texture> view) => Direct3D.Finish();
}
