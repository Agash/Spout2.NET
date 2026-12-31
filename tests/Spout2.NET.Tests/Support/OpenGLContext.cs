using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Spout2.NET.Tests.Native;

namespace Spout2.NET.Tests.Support;

/// <summary>An OpenGL context on a hidden window, current on the thread that made it.</summary>
[SuppressMessage(
    "Usage",
    "CA2216",
    Justification = "A finalizer runs on another thread, which can end neither the context nor the window."
)]
internal sealed class OpenGLContext : IDisposable
{
    // SAFETY: the texts are terminated, and what the calls read are locals.
    private readonly nint _window;
    private readonly nint _surface;
    private readonly nint _context;

    public OpenGLContext()
    {
        unsafe
        {
            fixed (char* kind = "STATIC")
            fixed (char* title = "Spout2.NET tests")
            {
                _window = NativeMethods.CreateWindowExW(
                    0,
                    kind,
                    title,
                    NativeMethods.WS_OVERLAPPEDWINDOW,
                    0,
                    0,
                    16,
                    16,
                    0,
                    0,
                    0,
                    lpParam: null
                );
            }

            _surface = NativeMethods.GetDC(_window);
            PIXELFORMATDESCRIPTOR format = new()
            {
                nSize = (ushort)sizeof(PIXELFORMATDESCRIPTOR),
                nVersion = 1,
                dwFlags =
                    NativeMethods.PFD_DRAW_TO_WINDOW
                    | NativeMethods.PFD_SUPPORT_OPENGL
                    | NativeMethods.PFD_DOUBLEBUFFER,
                cColorBits = 32,
            };
            _ = NativeMethods.SetPixelFormat(
                _surface,
                NativeMethods.ChoosePixelFormat(_surface, &format),
                &format
            );
        }

        _context = NativeMethods.wglCreateContext(_surface);
        if (_context == 0 || NativeMethods.wglMakeCurrent(_surface, _context) == 0)
        {
            Dispose();
            throw new AssertInconclusiveException("This computer has no OpenGL.");
        }
    }

    public static string? Renderer =>
        unsafe(
            Marshal.PtrToStringUTF8((nint)NativeMethods.glGetString(NativeMethods.GL_RENDERER))
        );

    public static void ReleaseCurrent() => _ = NativeMethods.wglMakeCurrent(0, 0);

    public void MakeCurrent() => _ = NativeMethods.wglMakeCurrent(_surface, _context);

    public void Dispose()
    {
        ReleaseCurrent();
        _ = NativeMethods.wglDeleteContext(_context);
        _ = NativeMethods.ReleaseDC(_window, _surface);
        _ = NativeMethods.DestroyWindow(_window);
    }
}
