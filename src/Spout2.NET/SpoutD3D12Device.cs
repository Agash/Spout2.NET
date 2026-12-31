#pragma warning disable IDE0380 // The modifier makes the callers vouch for what they pass (see the safety notes); the rule only looks at the body.
using Spout2.NET.Direct3D;
using Spout2.NET.Native;

namespace Spout2.NET;

/// <summary>
/// An application's Direct3D 12 device: Spout's shared textures are opened on it, and copies are recorded on the
/// application's queue.
/// </summary>
/// <remarks>
/// Only Direct3D 11 gives a texture the kind of shared handle that Spout publishes, so the instance also has a
/// Direct3D 11 device on the same GPU.
/// </remarks>
public sealed class SpoutD3D12Device : SpoutDevice<D3D12Texture>
{
    private readonly D3D12Queue _queue;

    private SpoutD3D12Device(D3D11Context direct3D, D3D12Queue queue, SpoutDeviceOptions? options)
        : base(direct3D, options) => _queue = queue;

    // Direct3D 11 and 12 submit to queues of their own.
    internal override bool IsOrderedWithDirect3D11 => false;

    internal override bool NeedsSharedTextures => true;

    /// <summary>Uses the application's device and queue.</summary>
    /// <safety>
    /// The pointers are a live <c>ID3D12Device*</c> and a live <c>ID3D12CommandQueue*</c> of that device.
    /// </safety>
    /// <param name="device">The <c>ID3D12Device*</c>. The instance adds a reference of its own.</param>
    /// <param name="commandQueue">
    /// The <c>ID3D12CommandQueue*</c>, a direct queue: copies run on it behind the application's own work. The instance
    /// adds a reference of its own.
    /// </param>
    /// <param name="options">What the device uses of the application.</param>
    /// <returns>The device.</returns>
    public static unsafe SpoutD3D12Device FromDevice(
        nint device,
        nint commandQueue,
        SpoutDeviceOptions? options = null
    )
    {
        ArgumentOutOfRangeException.ThrowIfZero(device);
        ArgumentOutOfRangeException.ThrowIfZero(commandQueue);

        // SAFETY: the caller's promise; the queue adds references of its own.
        D3D12Queue queue = new(
            unsafe(new ComPtr<ID3D12Device>(device)),
            unsafe(new ComPtr<ID3D12CommandQueue>(commandQueue))
        );
        try
        {
            return new SpoutD3D12Device(D3D11Context.Create(queue.AdapterLuid), queue, options);
        }
        catch
        {
            queue.Dispose();
            throw;
        }
    }

    internal override TextureView<D3D12Texture> View(
        ComPtr<ID3D11Texture2D> texture,
        nint sharedHandle
    ) => new D3D12View(_queue.Open(sharedHandle));

    internal override FrameShape Describe(D3D12Texture texture, string parameter) =>
        D3D12Queue.Describe(texture, parameter);

    internal override void Copy(D3D12Texture source, D3D12Texture destination) =>
        _queue.Copy(source, destination);

    internal override void Finish(TextureView<D3D12Texture> view) => _queue.Finish();

    private protected override void Dispose(bool disposing)
    {
        _queue.Dispose();
        base.Dispose(disposing);
    }
}
