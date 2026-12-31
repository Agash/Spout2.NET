#pragma warning disable IDE0380 // The modifier makes the callers vouch for what they pass (see the safety notes); the rule only looks at the body.
using Spout2.NET.Native;

namespace Spout2.NET.Direct3D;

// The application's Direct3D 12 device and queue, with a command list of the library's own for copies.
internal sealed class D3D12Queue : IDisposable
{
    // SAFETY: the objects are alive until Dispose, which every member checks; out pointers are locals; a resource
    // is alive for the call it is passed to, and by the caller's promise until the queue has finished with it.
    private static readonly TimeSpan _limit = TimeSpan.FromSeconds(10);

    private readonly Lock _gate = new();
    private readonly AutoResetEvent _finished = new(initialState: false);
    private readonly ComPtr<ID3D12Device> _device;
    private readonly ComPtr<ID3D12CommandQueue> _queue;
    private readonly ComPtr<ID3D12CommandAllocator> _allocator;
    private readonly ComPtr<ID3D12GraphicsCommandList> _list;
    private readonly ComPtr<ID3D12Fence> _fence;
    private ulong _submitted;
    private bool _disposed;

    // Adds references of its own.
    public D3D12Queue(ComPtr<ID3D12Device> device, ComPtr<ID3D12CommandQueue> queue)
    {
        _device = device.Share();
        _queue = queue.Share();
        try
        {
            unsafe
            {
                void* created;
                device.Object.CreateCommandAllocator(
                    D3D12_COMMAND_LIST_TYPE.D3D12_COMMAND_LIST_TYPE_DIRECT,
                    ComPtr<ID3D12CommandAllocator>.Id,
                    &created
                );
                _allocator = new ComPtr<ID3D12CommandAllocator>((ID3D12CommandAllocator*)created);
                device.Object.CreateCommandList(
                    0,
                    D3D12_COMMAND_LIST_TYPE.D3D12_COMMAND_LIST_TYPE_DIRECT,
                    _allocator.Pointer,
                    pInitialState: null,
                    ComPtr<ID3D12GraphicsCommandList>.Id,
                    &created
                );
                _list = new ComPtr<ID3D12GraphicsCommandList>((ID3D12GraphicsCommandList*)created);
                _list.Object.Close();
                device.Object.CreateFence(
                    0,
                    D3D12_FENCE_FLAGS.D3D12_FENCE_FLAG_NONE,
                    ComPtr<ID3D12Fence>.Id,
                    &created
                );
                _fence = new ComPtr<ID3D12Fence>((ID3D12Fence*)created);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public long AdapterLuid
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return unsafe(_device.Object.GetAdapterLuid()).ToInt64();
        }
    }

    public static FrameShape Describe(D3D12Texture texture, string parameter)
    {
        if (texture.NativePointer == 0)
        {
            throw new ArgumentException("There is no texture.", parameter);
        }

        D3D12_RESOURCE_DESC description =
            unsafe(
            new ComPtr<ID3D12Resource>(texture.NativePointer).Object.GetDesc()
        );
        return
            description.Dimension != D3D12_RESOURCE_DIMENSION.D3D12_RESOURCE_DIMENSION_TEXTURE2D
            || description.DepthOrArraySize != 1
            || description.MipLevels != 1
            || description.SampleDesc.Count != 1
            ? throw new ArgumentException(
                $"The resource is a {description.Dimension} with {description.MipLevels} mip levels, {description.DepthOrArraySize} slices and {description.SampleDesc.Count} samples; Spout shares single images.",
                parameter
            )
            : new FrameShape(
                (int)description.Width,
                (int)description.Height,
                (SpoutFormat)description.Format
            );
    }

    // A Direct3D 11 shared texture as a resource of the application's device.
    public ComPtr<ID3D12Resource> Open(nint sharedHandle)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        unsafe
        {
            void* resource;
            _device.Object.OpenSharedHandle(sharedHandle, ComPtr<ID3D12Resource>.Id, &resource);
            return new ComPtr<ID3D12Resource>((ID3D12Resource*)resource);
        }
    }

    // Copies on the application's queue, behind its own work on it, and leaves both in the state they came in.
    public void Copy(D3D12Texture source, D3D12Texture destination)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            // The list's memory is free again once the queue is through with the copy before.
            Wait(_submitted);
            unsafe
            {
                var from = (ID3D12Resource*)source.NativePointer;
                var to = (ID3D12Resource*)destination.NativePointer;
                _allocator.Object.Reset();
                _list.Object.Reset(_allocator.Pointer, pInitialState: null);
                Transition(
                    from,
                    (D3D12_RESOURCE_STATES)source.State,
                    D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_COPY_SOURCE
                );
                Transition(
                    to,
                    (D3D12_RESOURCE_STATES)destination.State,
                    D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_COPY_DEST
                );
                _list.Object.CopyResource(to, from);
                Transition(
                    from,
                    D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_COPY_SOURCE,
                    (D3D12_RESOURCE_STATES)source.State
                );
                Transition(
                    to,
                    D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_COPY_DEST,
                    (D3D12_RESOURCE_STATES)destination.State
                );
                _list.Object.Close();
                var list = (ID3D12CommandList*)_list.Pointer;
                _queue.Object.ExecuteCommandLists(1, &list);
            }

            Signal();
        }
    }

    // Returns when the GPU has finished everything on the application's queue so far.
    public void Finish()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            Signal();
            Wait(_submitted);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            // The list and its memory have to outlive their last copy.
            if (!_fence.IsNull)
            {
                Wait(_submitted);
            }

            _disposed = true;
        }

        _list.Dispose();
        _allocator.Dispose();
        _fence.Dispose();
        _queue.Dispose();
        _device.Dispose();
        _finished.Dispose();
    }

    private void Signal()
    {
        unsafe
        {
            _queue.Object.Signal(_fence.Pointer, _submitted + 1);
        }

        _submitted++;
    }

    private void Wait(ulong value)
    {
        if (unsafe(_fence.Object.GetCompletedValue()) >= value)
        {
            return;
        }

        unsafe
        {
            _fence.Object.SetEventOnCompletion(
                value,
                _finished.SafeWaitHandle.DangerousGetHandle()
            );
        }

        if (!_finished.WaitOne(_limit))
        {
            throw new SpoutException("The GPU did not finish its work.");
        }
    }

    /// <safety>The resource is alive until the queue has finished the list.</safety>
    private unsafe void Transition(
        ID3D12Resource* resource,
        D3D12_RESOURCE_STATES before,
        D3D12_RESOURCE_STATES after
    )
    {
        if (before == after)
        {
            // Direct3D refuses a transition that changes nothing.
            return;
        }

        D3D12_RESOURCE_BARRIER barrier = new()
        {
            Type = D3D12_RESOURCE_BARRIER_TYPE.D3D12_RESOURCE_BARRIER_TYPE_TRANSITION,
            Transition = new D3D12_RESOURCE_TRANSITION_BARRIER
            {
                pResource = resource,
                Subresource = NativeMethods.D3D12_RESOURCE_BARRIER_ALL_SUBRESOURCES,
                StateBefore = before,
                StateAfter = after,
            },
        };
        unsafe
        {
            _list.Object.ResourceBarrier(1, &barrier);
        }
    }
}
