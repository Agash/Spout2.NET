#pragma warning disable IDE0380 // The modifier makes the callers vouch for what they pass (see the safety notes); the rule only looks at the body.
using System.Runtime.InteropServices;
using Spout2.NET.Native;

namespace Spout2.NET.Protocol;

// Another application's map, opened for one read under its guard. A receiver reads its sender's maps this way for
// every frame, as the SDK does: a sender that is gone, crashed or not, is one whose map does not open, and a map held
// open would stay. It takes no managed object.
[StructLayout(LayoutKind.Auto)]
internal readonly ref struct SharedMemoryView : IDisposable
{
    // SAFETY: the handles and the view are open from Open to Dispose; the names are terminated.
    private const string GuardSuffix = "_mutex";

    private readonly nint _map;
    private readonly nint _guard;
    private readonly unsafe void* _view;
    private readonly int _length;

    /// <safety>The view is mapped with this length at least, and the guard is held.</safety>
    private unsafe SharedMemoryView(nint map, nint guard, void* view, int length)
    {
        _map = map;
        _guard = guard;
        unsafe
        {
            _view = view;
        }

        _length = length;
    }

    // False when there was no such map, it was smaller, or the guard stayed held. The view is empty then.
    public bool IsOpen => _map != 0;

    public ReadOnlySpan<byte> Bytes
    {
        get
        {
            unsafe
            {
                return new ReadOnlySpan<byte>(_view, _length);
            }
        }
    }

    // Whether there is a map of the name.
    public static bool Exists(string name)
    {
        nint map = OpenMap(name);
        if (map == 0)
        {
            return false;
        }

        _ = NativeMethods.CloseHandle(map);
        return true;
    }

    // Opens the map's first bytes.
    public static SharedMemoryView Open(string name, int length)
    {
        nint map = OpenMap(name);
        if (map == 0)
        {
            return default;
        }

        unsafe
        {
            void* data = NativeMethods.MapViewOfFile(
                map,
                NativeMethods.FILE_MAP_READ,
                0,
                0,
                (nuint)length
            );
            nint guard = data is null ? 0 : OpenGuard(name);
            if (
                guard != 0
                && NativeMethods.WaitForSingleObject(guard, SharedMemory.TimeoutMilliseconds)
                    // Abandoned, it is held as well: see SharedMemory.Acquire.
                    is NativeMethods.WAIT_OBJECT_0
                        or NativeMethods.WAIT_ABANDONED
            )
            {
                return new SharedMemoryView(map, guard, data, length);
            }

            Close(map, guard, data);
            return default;
        }
    }

    public void Dispose()
    {
        if (IsOpen)
        {
            _ = NativeMethods.ReleaseMutex(_guard);
            unsafe
            {
                Close(_map, _guard, _view);
            }
        }
    }

    private static nint OpenMap(string name)
    {
        unsafe
        {
            fixed (char* text = name)
            {
                return NativeMethods.OpenFileMappingW(NativeMethods.FILE_MAP_READ, 0, text);
            }
        }
    }

    private static nint OpenGuard(string name)
    {
        Span<char> guard = stackalloc char[name.Length + GuardSuffix.Length + 1];
        name.CopyTo(guard);
        GuardSuffix.CopyTo(guard[name.Length..]);
        guard[^1] = '\0';
        unsafe
        {
            fixed (char* text = guard)
            {
                // Made when it is missing.
                return NativeMethods.CreateMutexW(lpMutexAttributes: null, 0, text);
            }
        }
    }

    /// <safety>The view is null or mapped, and nothing uses it any more.</safety>
    private static unsafe void Close(nint map, nint guard, void* view)
    {
        if (view is not null)
        {
            _ = unsafe(NativeMethods.UnmapViewOfFile(view));
        }

        if (guard != 0)
        {
            _ = NativeMethods.CloseHandle(guard);
        }

        _ = NativeMethods.CloseHandle(map);
    }
}
