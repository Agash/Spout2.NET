using Spout2.NET.Native;

namespace Spout2.NET.Direct3D;

// The Direct3D 11 device Spout's shared textures are made and opened on, with its immediate context.
internal sealed class D3D11Context : IDisposable
{
    // SAFETY: the device and its context are alive until Dispose, which every member checks through Device and
    // Context; out pointers are locals; a texture is alive for the call it is passed to.
    // Far beyond the two seconds after which Windows resets a GPU that hangs.
    private static readonly TimeSpan _limit = TimeSpan.FromSeconds(10);

    private readonly Lock _finishing = new();
    private readonly Lock _reading = new();
    private readonly AutoResetEvent _finished = new(initialState: false);
    private readonly ComPtr<ID3D11Device> _device;
    private readonly ComPtr<ID3D11DeviceContext> _context;
    private readonly ComPtr<IDXGIDevice2> _dxgi;
    private ComPtr<ID3D11Texture2D> _staging;
    private FrameShape _stagingShape;
    private bool _disposed;

    // Takes the device over.
    public D3D11Context(ComPtr<ID3D11Device> device)
    {
        _device = device;
        try
        {
            unsafe
            {
                ID3D11DeviceContext* context;
                device.Object.GetImmediateContext(&context);
                _context = new ComPtr<ID3D11DeviceContext>(context);
            }

            // Spout2.NET copies on the immediate context from the thread that sends or receives; this serializes
            // the application's own use of the context with that.
            using (ComPtr<ID3D11Multithread> threads = _context.Query<ID3D11Multithread>())
            {
                _ = unsafe(threads.Object.SetMultithreadProtected(1));
            }

            _dxgi = device.Query<IDXGIDevice2>();
            Adapter = AdapterOf(_dxgi);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public SpoutAdapter Adapter { get; }

    public ComPtr<ID3D11Device> Device
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _device;
        }
    }

    public ComPtr<ID3D11DeviceContext> Context
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _context;
        }
    }

    // A device on the adapter, or on the system's default GPU.
    public static D3D11Context Create(long? luid)
    {
        using ComPtr<IDXGIAdapter1> adapter = luid is long wanted
            ? DxgiAdapters.Find(wanted)
            : default;
        unsafe
        {
            ID3D11Device* device;
            NativeMethods
                .D3D11CreateDevice(
                    (IDXGIAdapter*)adapter.Pointer,
                    adapter.IsNull
                        ? D3D_DRIVER_TYPE.D3D_DRIVER_TYPE_HARDWARE
                        : D3D_DRIVER_TYPE.D3D_DRIVER_TYPE_UNKNOWN,
                    0,
                    (uint)D3D11_CREATE_DEVICE_FLAG.D3D11_CREATE_DEVICE_BGRA_SUPPORT,
                    pFeatureLevels: null,
                    0,
                    NativeMethods.D3D11_SDK_VERSION,
                    &device,
                    pFeatureLevel: null,
                    ppImmediateContext: null
                )
                .ThrowIfFailed();
            return new D3D11Context(new ComPtr<ID3D11Device>(device));
        }
    }

    public static D3D11_TEXTURE2D_DESC Describe(ComPtr<ID3D11Texture2D> texture)
    {
        D3D11_TEXTURE2D_DESC description;
        unsafe
        {
            texture.Object.GetDesc(&description);
        }

        return description;
    }

    public ComPtr<ID3D11Texture2D> CreateTexture(D3D11_TEXTURE2D_DESC description)
    {
        unsafe
        {
            ID3D11Texture2D* texture;
            Device.Object.CreateTexture2D(&description, pInitialData: null, &texture);
            return new ComPtr<ID3D11Texture2D>(texture);
        }
    }

    // Opens a shared texture. Direct3D reports one that is on another GPU, or gone, as an invalid argument.
    public HResult TryOpen(nint sharedHandle, out ComPtr<ID3D11Texture2D> texture)
    {
        unsafe
        {
            void* opened = null;
            HResult result = Device.Object.OpenSharedResource(
                sharedHandle,
                ComPtr<ID3D11Texture2D>.Id,
                &opened
            );
            texture = new ComPtr<ID3D11Texture2D>((ID3D11Texture2D*)opened);
            return result;
        }
    }

    // The shape of a texture the application hands over, which has to be on this device and hold one image.
    public FrameShape Describe(D3D11Texture texture, string parameter)
    {
        if (texture.NativePointer == 0)
        {
            throw new ArgumentException("There is no texture.", parameter);
        }

        ComPtr<ID3D11Texture2D> own = unsafe(new ComPtr<ID3D11Texture2D>(texture.NativePointer));
        unsafe
        {
            ID3D11Device* owner;
            own.Object.GetDevice(&owner);
            using ComPtr<ID3D11Device> held = new(owner);
            if (held != Device)
            {
                throw new ArgumentException(
                    "The texture belongs to another Direct3D device.",
                    parameter
                );
            }
        }

        D3D11_TEXTURE2D_DESC description = Describe(own);
        return
            description.MipLevels != 1
            || description.ArraySize != 1
            || description.SampleDesc.Count != 1
            ? throw new ArgumentException(
                $"The texture has {description.MipLevels} mip levels, {description.ArraySize} slices and {description.SampleDesc.Count} samples; Spout shares single images.",
                parameter
            )
            : new FrameShape(
                (int)description.Width,
                (int)description.Height,
                (SpoutFormat)description.Format
            );
    }

    public void Copy(ComPtr<ID3D11Texture2D> source, ComPtr<ID3D11Texture2D> destination)
    {
        unsafe
        {
            Context.Object.CopyResource(
                (ID3D11Resource*)destination.Pointer,
                (ID3D11Resource*)source.Pointer
            );
        }
    }

    // Writes rows into the texture. The caller has checked that they hold a frame of its shape.
    public void Write(ReadOnlySpan<byte> rows, int stride, ComPtr<ID3D11Texture2D> destination)
    {
        unsafe
        {
            fixed (byte* source = rows)
            {
                Context.Object.UpdateSubresource(
                    (ID3D11Resource*)destination.Pointer,
                    0,
                    pDstBox: null,
                    source,
                    (uint)stride,
                    0
                );
            }
        }
    }

    // Reads the texture's rows through a staging texture, which is kept for the next frame of the shape. Mapping
    // it waits for the copy.
    public void Read(
        ComPtr<ID3D11Texture2D> source,
        FrameShape shape,
        Span<byte> destination,
        int stride
    )
    {
        lock (_reading)
        {
            if (_staging.IsNull || _stagingShape != shape)
            {
                _staging.Dispose();
                _staging = default;
                _staging = CreateTexture(
                    shape.Describe(default) with
                    {
                        Usage = D3D11_USAGE.D3D11_USAGE_STAGING,
                        CPUAccessFlags = (uint)D3D11_CPU_ACCESS_FLAG.D3D11_CPU_ACCESS_READ,
                    }
                );
                _stagingShape = shape;
            }

            Copy(source, _staging);
            unsafe
            {
                var staging = (ID3D11Resource*)_staging.Pointer;
                D3D11_MAPPED_SUBRESOURCE mapped;
                Context.Object.Map(staging, 0, D3D11_MAP.D3D11_MAP_READ, 0, &mapped);
                try
                {
                    int pitch = (int)mapped.RowPitch;
                    ReadOnlySpan<byte> rows = new(mapped.pData, shape.PixelsLength(pitch));
                    if (pitch == stride)
                    {
                        rows.CopyTo(destination);
                        return;
                    }

                    int length = shape.RowLength;
                    for (int row = 0; row < shape.Height; row++)
                    {
                        rows.Slice(row * pitch, length).CopyTo(destination[(row * stride)..]);
                    }
                }
                finally
                {
                    Context.Object.Unmap(staging, 0);
                }
            }
        }
    }

    // Returns when the GPU has finished what the context was given so far. Spout's lock orders only the CPU: a
    // copy still queued when the lock is released can run after the other side's next one, and deliver the
    // previous frame or the next.
    public void Finish()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        lock (_finishing)
        {
            // It submits what is queued, and sets the event behind it.
            unsafe
            {
                _dxgi.Object.EnqueueSetEvent(_finished.SafeWaitHandle.DangerousGetHandle());
            }

            if (!_finished.WaitOne(_limit))
            {
                throw new SpoutException("The GPU did not finish its work.");
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _staging.Dispose();
        _dxgi.Dispose();
        _context.Dispose();
        _device.Dispose();
        _finished.Dispose();
    }

    private static SpoutAdapter AdapterOf(ComPtr<IDXGIDevice2> device)
    {
        unsafe
        {
            using ComPtr<IDXGIDevice> dxgi = device.Query<IDXGIDevice>();
            IDXGIAdapter* found;
            dxgi.Object.GetAdapter(&found);
            using ComPtr<IDXGIAdapter> adapter = new(found);
            using ComPtr<IDXGIAdapter1> described = adapter.Query<IDXGIAdapter1>();
            return DxgiAdapters.Describe(described);
        }
    }
}
