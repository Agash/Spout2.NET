using System.Diagnostics.CodeAnalysis;
using Spout2.NET.Direct3D;
using Spout2.NET.Native;

namespace Spout2.NET;

/// <summary>
/// The graphics device an application shares frames from and receives them on. Spout shares a texture only between
/// devices on the same GPU, so the device's <see cref="Adapter"/> decides which senders a receiver can open.
/// </summary>
/// <typeparam name="TTexture">
/// The textures of the application's graphics API: <see cref="D3D11Texture"/>, <see cref="D3D12Texture"/> or
/// <see cref="OpenGLTexture"/>.
/// </typeparam>
/// <remarks>Dispose the device after its senders, receivers and frame copies.</remarks>
public abstract class SpoutDevice<TTexture> : IDisposable
    where TTexture : struct
{
    // Takes the Direct3D 11 device over.
    private protected SpoutDevice(D3D11Context direct3D, SpoutDeviceOptions? options)
    {
        Direct3D = direct3D;
        Options = options ?? new SpoutDeviceOptions();
        Options
            .LoggerFactory.CreateLogger("Spout2.NET.SpoutDevice")
            .Created(typeof(TTexture).Name, Adapter.Name, Adapter.Luid);
    }

    /// <summary>Gets the GPU the device is on.</summary>
    public SpoutAdapter Adapter => Direct3D.Adapter;

    internal D3D11Context Direct3D { get; }

    internal SpoutDeviceOptions Options { get; }

    // Whether the API's work and Direct3D 11's on a texture run in the order they were given.
    internal virtual bool IsOrderedWithDirect3D11 => true;

    // Whether the API opens a texture by its shared handle.
    internal virtual bool NeedsSharedTextures => false;

    // Whether a copy converts between formats.
    internal virtual bool ConvertsFormats => false;

    // What a sender on the device records about itself.
    internal virtual uint PartnerId => 0;

    /// <summary>Makes a sender, which other applications see with its first frame.</summary>
    /// <param name="name">
    /// The name other applications see: at most 255 bytes in the system's code page, and used by no other sender.
    /// </param>
    /// <param name="options">How the sender publishes.</param>
    /// <returns>The sender.</returns>
    /// <exception cref="SpoutException">Another sender uses the name.</exception>
    public SpoutSender<TTexture> CreateSender(string name, SpoutSenderOptions? options = null) =>
        new(this, name, options ?? new SpoutSenderOptions());

    /// <summary>Makes a receiver.</summary>
    /// <param name="options">Which sender it receives from, and how it waits for frames.</param>
    /// <returns>The receiver.</returns>
    public SpoutReceiver<TTexture> CreateReceiver(SpoutReceiverOptions? options = null) =>
        new(this, options ?? new SpoutReceiverOptions());

    /// <inheritdoc/>
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    // The application's view of a Direct3D 11 texture.
    internal abstract TextureView<TTexture> View(
        ComPtr<ID3D11Texture2D> texture,
        nint sharedHandle
    );

    // The shape of a texture the application hands over, or why it cannot be shared.
    internal abstract FrameShape Describe(TTexture texture, string parameter);

    // Copies on the application's API, behind its work so far.
    internal abstract void Copy(TTexture source, TTexture destination);

    // Returns when the application's work so far has finished, with the view back in Direct3D 11's hands.
    internal abstract void Finish(TextureView<TTexture> view);

    // Ends the application's use of a view. The wait is only for work nothing else orders.
    internal void Release(TextureView<TTexture> view, bool ordersGpuWork)
    {
        if (ordersGpuWork && IsOrderedWithDirect3D11)
        {
            view.Unlock();
        }
        else
        {
            Finish(view);
        }
    }

    // Releases what the device holds.
    [SuppressMessage(
        "Design",
        "CA1063",
        Justification = "Only the library derives from the type: its constructors are private protected."
    )]
    private protected virtual void Dispose(bool disposing) => Direct3D.Dispose();
}
