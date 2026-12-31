using Spout2.NET.Direct3D;
using Spout2.NET.Native;

namespace Spout2.NET.Tests.Support;

/// <summary>A Direct3D 12 application: its device, its queue, and textures in the common state.</summary>
internal sealed class D3D12Application : TestApplication<D3D12Texture>
{
    // SAFETY: the device, the queue and the textures are alive until Dispose; what Direct3D writes to are locals.
    private readonly ComPtr<ID3D12Device> _device;
    private readonly ComPtr<ID3D12CommandQueue> _commands;
    private readonly List<ComPtr<ID3D12Resource>> _textures = [];

    // The copies the application makes for itself.
    private readonly D3D12Queue _queue;

    private D3D12Application(ComPtr<ID3D12Device> device, ComPtr<ID3D12CommandQueue> commands)
    {
        _device = device;
        _commands = commands;
        _queue = new D3D12Queue(device, commands);
        Device = unsafe(SpoutD3D12Device.FromDevice(device.Address, commands.Address));
    }

    public override SpoutD3D12Device Device { get; }

    public nint DevicePointer => _device.Address;

    public nint QueuePointer => _commands.Address;

    public static D3D12Application Create(SpoutAdapter? adapter = null)
    {
        using ComPtr<IDXGIAdapter1> gpu = DxgiAdapters.Find((adapter ?? TestAdapters.Default).Luid);
        unsafe
        {
            Guid id = ComPtr<ID3D12Device>.Id;
            void* created;
            Native
                .NativeMethods.D3D12CreateDevice(
                    gpu.Pointer,
                    D3D_FEATURE_LEVEL.D3D_FEATURE_LEVEL_11_0,
                    &id,
                    &created
                )
                .ThrowIfFailed();
            ComPtr<ID3D12Device> device = new((ID3D12Device*)created);
            D3D12_COMMAND_QUEUE_DESC description = new()
            {
                Type = D3D12_COMMAND_LIST_TYPE.D3D12_COMMAND_LIST_TYPE_DIRECT,
            };
            device.Object.CreateCommandQueue(&description, ComPtr<ID3D12CommandQueue>.Id, &created);
            return new D3D12Application(
                device,
                new ComPtr<ID3D12CommandQueue>((ID3D12CommandQueue*)created)
            );
        }
    }

    public override D3D12Texture CreateTexture(int width, int height)
    {
        unsafe
        {
            D3D12_HEAP_PROPERTIES heap = new() { Type = D3D12_HEAP_TYPE.D3D12_HEAP_TYPE_DEFAULT };
            D3D12_RESOURCE_DESC description = new()
            {
                Dimension = D3D12_RESOURCE_DIMENSION.D3D12_RESOURCE_DIMENSION_TEXTURE2D,
                Width = (ulong)width,
                Height = (uint)height,
                DepthOrArraySize = 1,
                MipLevels = 1,
                Format = DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM,
                SampleDesc = new DXGI_SAMPLE_DESC { Count = 1 },
                Flags = D3D12_RESOURCE_FLAGS.D3D12_RESOURCE_FLAG_ALLOW_RENDER_TARGET,
            };
            void* created;
            _device.Object.CreateCommittedResource(
                &heap,
                D3D12_HEAP_FLAGS.D3D12_HEAP_FLAG_NONE,
                &description,
                D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_COMMON,
                pOptimizedClearValue: null,
                ComPtr<ID3D12Resource>.Id,
                &created
            );
            ComPtr<ID3D12Resource> texture = new((ID3D12Resource*)created);
            _textures.Add(texture);
            return new D3D12Texture(texture.Address);
        }
    }

    public override void Write(D3D12Texture texture, ReadOnlySpan<byte> pixels)
    {
        FrameShape shape = ShapeOf(texture);
        using FrameTexture<D3D12Texture> staging = CreateStaging(shape);
        Device.Direct3D.Write(pixels, shape.RowLength, staging.Direct3D);
        Device.Direct3D.Finish();
        _queue.Copy(staging.View.Texture, texture);
        _queue.Finish();
    }

    public override byte[] Read(D3D12Texture texture)
    {
        FrameShape shape = ShapeOf(texture);
        using FrameTexture<D3D12Texture> staging = CreateStaging(shape);
        _queue.Copy(texture, staging.View.Texture);
        _queue.Finish();
        byte[] pixels = new byte[shape.PixelsLength(shape.RowLength)];
        Device.Direct3D.Read(staging.Direct3D, shape, pixels, shape.RowLength);
        return pixels;
    }

    protected override void Dispose(bool disposing)
    {
        _queue.Dispose();
        base.Dispose(disposing);
        foreach (ComPtr<ID3D12Resource> texture in _textures)
        {
            texture.Dispose();
        }

        _commands.Dispose();
        _device.Dispose();
    }

    private FrameTexture<D3D12Texture> CreateStaging(FrameShape shape) =>
        FrameTexture<D3D12Texture>.CreateShared(Device, shape, shaderWritable: false);
}
