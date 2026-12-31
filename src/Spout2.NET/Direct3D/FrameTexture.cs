using System.Globalization;
using Spout2.NET.Native;

namespace Spout2.NET.Direct3D;

// A texture that holds a frame: the Direct3D 11 one, and the application's view of it.
internal sealed class FrameTexture<TTexture> : IDisposable
    where TTexture : struct
{
    private readonly SpoutDevice<TTexture> _device;

    // Takes the texture over. The shared handle is 0 for one no other device opens.
    public FrameTexture(
        SpoutDevice<TTexture> device,
        ComPtr<ID3D11Texture2D> texture,
        FrameShape shape,
        nint sharedHandle
    )
    {
        _device = device;
        Direct3D = texture;
        Shape = shape;
        SharedHandle = sharedHandle;
        try
        {
            View = device.View(texture, sharedHandle);
        }
        catch
        {
            texture.Dispose();
            throw;
        }
    }

    public FrameShape Shape { get; }

    public nint SharedHandle { get; }

    public TextureView<TTexture> View { get; }

    public ComPtr<ID3D11Texture2D> Direct3D { get; }

    // A texture as the SDK's spoutDirectX::CreateSharedDX11Texture makes it, which every receiver can open. One
    // that shaders write is open to compute work as well, and receivers see no difference.
    public static FrameTexture<TTexture> CreateShared(
        SpoutDevice<TTexture> device,
        FrameShape shape,
        bool shaderWritable
    )
    {
        ComPtr<ID3D11Texture2D> texture = device.Direct3D.CreateTexture(
            shape.Describe(
                D3D11_BIND_FLAG.D3D11_BIND_RENDER_TARGET
                    | D3D11_BIND_FLAG.D3D11_BIND_SHADER_RESOURCE
                    | (shaderWritable ? D3D11_BIND_FLAG.D3D11_BIND_UNORDERED_ACCESS : default),
                D3D11_RESOURCE_MISC_FLAG.D3D11_RESOURCE_MISC_SHARED
            )
        );
        nint handle;
        try
        {
            using ComPtr<IDXGIResource> resource = texture.Query<IDXGIResource>();

            // SAFETY: the texture is alive, and the handle a local.
            unsafe
            {
                resource.Object.GetSharedHandle(&handle);
            }
        }
        catch
        {
            texture.Dispose();
            throw;
        }

        return new FrameTexture<TTexture>(device, texture, shape, handle);
    }

    // Copies the frame into a texture of the application's, on its API.
    public void CopyTo(TTexture destination, string parameter)
    {
        FrameShape target = _device.Describe(destination, parameter);
        if (target.Width != Shape.Width || target.Height != Shape.Height)
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The destination is {target.Width}x{target.Height}, the frame {Shape.Width}x{Shape.Height}."
                ),
                parameter
            );
        }

        if (!_device.ConvertsFormats && !SpoutFormats.AreCopyable(Shape.Format, target.Format))
        {
            throw new ArgumentException(
                $"The destination is {target.Format}, which a {Shape.Format} frame cannot be copied to.",
                parameter
            );
        }

        _device.Copy(View.Texture, destination);
    }

    // Copies the frame into another texture of the library's, on Direct3D 11.
    public void CopyTo(FrameTexture<TTexture> destination)
    {
        bool isApplications = View.IsLocked;
        using (UseDirect3D())
        {
            _device.Direct3D.Copy(Direct3D, destination.Direct3D);
        }

        ThrowIfNotReturned(isApplications);

        if (!_device.IsOrderedWithDirect3D11)
        {
            _device.Direct3D.Finish();
        }
    }

    public void CopyPixelsTo(Span<byte> destination, int? stride)
    {
        int rowStride = stride ?? Shape.RowLength;
        int length = Shape.PixelsLength(rowStride);
        if (destination.Length < length)
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The frame needs {length} bytes at a stride of {rowStride}; the destination has {destination.Length}."
                ),
                nameof(destination)
            );
        }

        bool isApplications = View.IsLocked;
        using (UseDirect3D())
        {
            _device.Direct3D.Read(Direct3D, Shape, destination, rowStride);
        }

        ThrowIfNotReturned(isApplications);
    }

    public void Dispose()
    {
        View.Dispose();
        Direct3D.Dispose();
    }

    private Direct3DUse UseDirect3D() => new(View);

    private void ThrowIfNotReturned(bool isApplications)
    {
        if (isApplications && !View.IsLocked)
        {
            throw new SpoutException("The frame could not be handed back to OpenGL.");
        }
    }

    // Takes the texture from the application's API for as long as Direct3D 11 works on it.
    private readonly ref struct Direct3DUse : IDisposable
    {
        private readonly TextureView<TTexture>? _view;

        public Direct3DUse(TextureView<TTexture> view)
        {
            if (view.IsLocked)
            {
                view.Unlock();
                _view = view;
            }
        }

        public void Dispose() => _ = _view?.TryLock();
    }
}
