#pragma warning disable IDE0380 // A pointer type takes the modifier, which the rule overlooks.
using Spout2.NET.Native;

namespace Spout2.NET.OpenGL;

// The functions beyond OpenGL 1.1 that sharing takes, which belong to a context and are looked up while it is
// current: WGL_NV_DX_interop2 and framebuffer objects.
internal sealed class OpenGLFunctions
{
    // SAFETY: each address is the one the driver gives for the name, and the type is the one the registry of OpenGL
    // extensions declares for it.
    public const uint ReadFramebuffer = 0x8CA8;
    public const uint DrawFramebuffer = 0x8CA9;
    public const uint ReadFramebufferBinding = 0x8CAA;
    public const uint DrawFramebufferBinding = 0x8CA6;
    public const uint ColorAttachment0 = 0x8CE0;
    public const uint FramebufferComplete = 0x8CD5;
    public const uint TextureRectangle = 0x84F5;
    public const uint TextureBindingRectangle = 0x84F6;
    public const uint AccessReadWrite = 0x0001;

    // The highest of the small numbers some drivers return for a name they do not know.
    private const nint LastInvalid = 3;

    private readonly nint _context;

    private OpenGLFunctions(nint context) => _context = context;

    public unsafe delegate* unmanaged[Stdcall]<void*, nint> DXOpenDevice { get; private init; }

    public unsafe delegate* unmanaged[Stdcall]<nint, int> DXCloseDevice { get; private init; }

    public unsafe delegate* unmanaged[Stdcall]<nint, void*, uint, uint, uint, nint> DXRegisterObject
    {
        get;
        private init;
    }

    public unsafe delegate* unmanaged[Stdcall]<nint, nint, int> DXUnregisterObject
    {
        get;
        private init;
    }

    public unsafe delegate* unmanaged[Stdcall]<nint, int, nint*, int> DXLockObjects
    {
        get;
        private init;
    }

    public unsafe delegate* unmanaged[Stdcall]<nint, int, nint*, int> DXUnlockObjects
    {
        get;
        private init;
    }

    public unsafe delegate* unmanaged[Stdcall]<int, uint*, void> GenFramebuffers
    {
        get;
        private init;
    }

    public unsafe delegate* unmanaged[Stdcall]<int, uint*, void> DeleteFramebuffers
    {
        get;
        private init;
    }

    public unsafe delegate* unmanaged[Stdcall]<uint, uint, void> BindFramebuffer
    {
        get;
        private init;
    }

    public unsafe delegate* unmanaged[Stdcall]<
        uint,
        uint,
        uint,
        uint,
        int,
        void> FramebufferTexture2D { get; private init; }

    public unsafe delegate* unmanaged[Stdcall]<uint, uint> CheckFramebufferStatus
    {
        get;
        private init;
    }

    public unsafe delegate* unmanaged[Stdcall]<
        int,
        int,
        int,
        int,
        int,
        int,
        int,
        int,
        uint,
        uint,
        void> BlitFramebuffer { get; private init; }

    public bool IsCurrent => NativeMethods.wglGetCurrentContext() == _context;

    public static OpenGLFunctions LoadCurrent()
    {
        nint context = NativeMethods.wglGetCurrentContext();
        if (context == 0)
        {
            throw new InvalidOperationException("No OpenGL context is current on this thread.");
        }

        unsafe
        {
            return new OpenGLFunctions(context)
            {
                DXOpenDevice = (delegate* unmanaged[Stdcall]<void*, nint>)Find(
                    "wglDXOpenDeviceNV"u8
                ),
                DXCloseDevice = (delegate* unmanaged[Stdcall]<nint, int>)Find(
                    "wglDXCloseDeviceNV"u8
                ),
                DXRegisterObject = (delegate* unmanaged[Stdcall]<
                    nint,
                    void*,
                    uint,
                    uint,
                    uint,
                    nint>)Find("wglDXRegisterObjectNV"u8),
                DXUnregisterObject = (delegate* unmanaged[Stdcall]<nint, nint, int>)Find(
                    "wglDXUnregisterObjectNV"u8
                ),
                DXLockObjects = (delegate* unmanaged[Stdcall]<nint, int, nint*, int>)Find(
                    "wglDXLockObjectsNV"u8
                ),
                DXUnlockObjects = (delegate* unmanaged[Stdcall]<nint, int, nint*, int>)Find(
                    "wglDXUnlockObjectsNV"u8
                ),
                GenFramebuffers = (delegate* unmanaged[Stdcall]<int, uint*, void>)Find(
                    "glGenFramebuffers"u8
                ),
                DeleteFramebuffers = (delegate* unmanaged[Stdcall]<int, uint*, void>)Find(
                    "glDeleteFramebuffers"u8
                ),
                BindFramebuffer = (delegate* unmanaged[Stdcall]<uint, uint, void>)Find(
                    "glBindFramebuffer"u8
                ),
                FramebufferTexture2D = (delegate* unmanaged[Stdcall]<
                    uint,
                    uint,
                    uint,
                    uint,
                    int,
                    void>)Find("glFramebufferTexture2D"u8),
                CheckFramebufferStatus = (delegate* unmanaged[Stdcall]<uint, uint>)Find(
                    "glCheckFramebufferStatus"u8
                ),
                BlitFramebuffer = (delegate* unmanaged[Stdcall]<
                    int,
                    int,
                    int,
                    int,
                    int,
                    int,
                    int,
                    int,
                    uint,
                    uint,
                    void>)Find("glBlitFramebuffer"u8),
            };
        }
    }

    public void RequireCurrent()
    {
        if (!IsCurrent)
        {
            throw new InvalidOperationException(
                "The OpenGL context the Spout device was made for is not current on this thread."
            );
        }
    }

    private static nint Find(ReadOnlySpan<byte> name)
    {
        nint address;
        unsafe
        {
            // A literal, which is terminated.
            fixed (byte* text = name)
            {
                address = NativeMethods.wglGetProcAddress((sbyte*)text);
            }
        }

        return address is < -1 or > LastInvalid
            ? address
            : throw new SpoutException(
                $"The OpenGL context has no {System.Text.Encoding.ASCII.GetString(name)}, which sharing with Direct3D takes."
            );
    }
}
