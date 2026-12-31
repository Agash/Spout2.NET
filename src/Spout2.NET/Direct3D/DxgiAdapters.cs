using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Spout2.NET.Native;

namespace Spout2.NET.Direct3D;

// The adapters as DXGI enumerates them.
internal static class DxgiAdapters
{
    // SAFETY: every out pointer is a local, and an object is taken over from the call that returned it.
    public static ImmutableArray<SpoutAdapter> GetAll()
    {
        ImmutableArray<SpoutAdapter>.Builder adapters =
            ImmutableArray.CreateBuilder<SpoutAdapter>();
        foreach (ComPtr<IDXGIAdapter1> adapter in Enumerate())
        {
            using (adapter)
            {
                adapters.Add(Describe(adapter));
            }
        }

        return adapters.ToImmutable();
    }

    // The adapter with an identifier, owned by the caller.
    public static ComPtr<IDXGIAdapter1> Find(long luid)
    {
        foreach (ComPtr<IDXGIAdapter1> adapter in Enumerate())
        {
            if (Describe(adapter).Luid == luid)
            {
                return adapter;
            }

            adapter.Dispose();
        }

        throw new SpoutException($"There is no GPU with the identifier {luid:X16}.");
    }

    public static SpoutAdapter Describe(ComPtr<IDXGIAdapter1> adapter)
    {
        DXGI_ADAPTER_DESC1 description;
        unsafe
        {
            adapter.Object.GetDesc1(&description);
        }

        ReadOnlySpan<char> name =
            unsafe(
            MemoryMarshal.Cast<ushort, char>((ReadOnlySpan<ushort>)description.Description)
        );
        int end = name.IndexOf('\0');
        return new SpoutAdapter(
            description.AdapterLuid.ToInt64(),
            new string(end < 0 ? name : name[..end]),
            ((DXGI_ADAPTER_FLAG)description.Flags).HasFlag(
                DXGI_ADAPTER_FLAG.DXGI_ADAPTER_FLAG_SOFTWARE
            )
        );
    }

    public static long ToInt64(this LUID luid) => ((long)luid.HighPart << 32) | luid.LowPart;

    // Each adapter in turn, owned by the caller.
    private static IEnumerable<ComPtr<IDXGIAdapter1>> Enumerate()
    {
        using ComPtr<IDXGIFactory1> factory = CreateFactory();
        for (uint index = 0; TryGet(factory, index, out ComPtr<IDXGIAdapter1> adapter); index++)
        {
            yield return adapter;
        }
    }

    private static ComPtr<IDXGIFactory1> CreateFactory()
    {
        unsafe
        {
            Guid id = ComPtr<IDXGIFactory1>.Id;
            void* factory;
            NativeMethods.CreateDXGIFactory1(&id, &factory).ThrowIfFailed();
            return new ComPtr<IDXGIFactory1>((IDXGIFactory1*)factory);
        }
    }

    private static bool TryGet(
        ComPtr<IDXGIFactory1> factory,
        uint index,
        out ComPtr<IDXGIAdapter1> adapter
    )
    {
        unsafe
        {
            IDXGIAdapter1* found = null;
            HResult result = factory.Object.EnumAdapters1(index, &found);
            adapter = new ComPtr<IDXGIAdapter1>(found);
            if (result.Value == NativeMethods.DXGI_ERROR_NOT_FOUND)
            {
                return false;
            }

            result.ThrowIfFailed();
            return true;
        }
    }
}
