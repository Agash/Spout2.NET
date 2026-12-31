using Spout2.NET.Direct3D;
using Spout2.NET.Native;

namespace Spout2.NET.OpenGL;

// OpenGL's hold on the Direct3D 11 device (WGL_NV_DX_interop2), and copies between its textures. A copy is a
// framebuffer blit, which converts between formats and turns the image over where the two sides differ. It leaves
// the application's own bindings as they were.
internal sealed class OpenGLInterop : IDisposable
{
    // SAFETY: the functions are called with the context current, which every member checks first; what they write to
    // are locals; the Direct3D device outlives the interop.
    private readonly OpenGLFunctions _gl;
    private readonly nint _device;
    private uint _readFramebuffer;
    private uint _drawFramebuffer;

    private OpenGLInterop(OpenGLFunctions gl, nint device)
    {
        _gl = gl;
        _device = device;
    }

    public bool IsCurrent => _gl.IsCurrent;

    public static OpenGLInterop? OpenOrNull(OpenGLFunctions gl, ComPtr<ID3D11Device> device)
    {
        nint opened = unsafe(gl.DXOpenDevice(device.Pointer));
        return opened == 0 ? null : new OpenGLInterop(gl, opened);
    }

    // An OpenGL texture on the memory of a Direct3D 11 one.
    public OpenGLView Link(ComPtr<ID3D11Texture2D> texture)
    {
        _gl.RequireCurrent();
        unsafe
        {
            uint name;
            NativeMethods.glGenTextures(1, &name);
            nint linked = _gl.DXRegisterObject(
                _device,
                texture.Pointer,
                name,
                NativeMethods.GL_TEXTURE_2D,
                OpenGLFunctions.AccessReadWrite
            );
            if (linked == 0)
            {
                NativeMethods.glDeleteTextures(1, &name);
                throw new SpoutException("The texture could not be linked to an OpenGL texture.");
            }

            return new OpenGLView(this, name, linked);
        }
    }

    public void Unlink(uint name, nint linked)
    {
        unsafe
        {
            _ = _gl.DXUnregisterObject(_device, linked);
            NativeMethods.glDeleteTextures(1, &name);
        }
    }

    public bool TryLock(nint linked)
    {
        _gl.RequireCurrent();
        return unsafe(_gl.DXLockObjects(_device, 1, &linked)) != 0;
    }

    public void Unlock(nint linked)
    {
        _gl.RequireCurrent();
        _ = unsafe(_gl.DXUnlockObjects(_device, 1, &linked));
    }

    // Returns when the context's work so far has finished.
    public void Finish()
    {
        _gl.RequireCurrent();
        NativeMethods.glFinish();
    }

    // The size of a texture. Frames from OpenGL are shared as 8-bit BGRA, which every Spout application takes.
    public FrameShape Describe(OpenGLTexture texture, string parameter)
    {
        _gl.RequireCurrent();
        uint target = TargetOf(texture.Target);
        uint binding = texture.Target switch
        {
            OpenGLTextureTarget.Texture2D => NativeMethods.GL_TEXTURE_BINDING_2D,
            OpenGLTextureTarget.Rectangle => OpenGLFunctions.TextureBindingRectangle,
            _ => throw new ArgumentException(
                $"An OpenGL texture of kind {texture.Target} cannot be shared.",
                parameter
            ),
        };
        int width = 0;
        int height = 0;
        unsafe
        {
            int bound;
            NativeMethods.glGetIntegerv(binding, &bound);
            NativeMethods.glBindTexture(target, texture.Name);
            NativeMethods.glGetTexLevelParameteriv(
                target,
                0,
                NativeMethods.GL_TEXTURE_WIDTH,
                &width
            );
            NativeMethods.glGetTexLevelParameteriv(
                target,
                0,
                NativeMethods.GL_TEXTURE_HEIGHT,
                &height
            );
            NativeMethods.glBindTexture(target, (uint)bound);
        }

        return width <= 0 || height <= 0
            ? throw new ArgumentException(
                $"OpenGL texture {texture.Name} is empty or no texture of the context.",
                parameter
            )
            : new FrameShape(width, height, SpoutFormat.Bgra8Unorm);
    }

    // Copies between textures of the same size.
    public void Copy(OpenGLTexture source, OpenGLTexture destination)
    {
        (int width, int height, _) = Describe(source, nameof(source));
        bool turnsOver = source.IsTopDown != destination.IsTopDown;
        unsafe
        {
            if (_readFramebuffer == 0)
            {
                uint* names = stackalloc uint[2];
                _gl.GenFramebuffers(2, names);
                _readFramebuffer = names[0];
                _drawFramebuffer = names[1];
            }

            int boundRead;
            int boundDraw;
            NativeMethods.glGetIntegerv(OpenGLFunctions.ReadFramebufferBinding, &boundRead);
            NativeMethods.glGetIntegerv(OpenGLFunctions.DrawFramebufferBinding, &boundDraw);

            // A blit is cut to the scissor rectangle.
            bool scissor = NativeMethods.glIsEnabled(NativeMethods.GL_SCISSOR_TEST) != 0;
            if (scissor)
            {
                NativeMethods.glDisable(NativeMethods.GL_SCISSOR_TEST);
            }

            try
            {
                Attach(OpenGLFunctions.ReadFramebuffer, _readFramebuffer, source);
                Attach(OpenGLFunctions.DrawFramebuffer, _drawFramebuffer, destination);
                _gl.BlitFramebuffer(
                    0,
                    0,
                    width,
                    height,
                    0,
                    turnsOver ? height : 0,
                    width,
                    turnsOver ? 0 : height,
                    NativeMethods.GL_COLOR_BUFFER_BIT,
                    NativeMethods.GL_NEAREST
                );
            }
            finally
            {
                // A framebuffer would keep a deleted texture's memory.
                Detach(OpenGLFunctions.ReadFramebuffer, _readFramebuffer, source.Target);
                Detach(OpenGLFunctions.DrawFramebuffer, _drawFramebuffer, destination.Target);
                _gl.BindFramebuffer(OpenGLFunctions.ReadFramebuffer, (uint)boundRead);
                _gl.BindFramebuffer(OpenGLFunctions.DrawFramebuffer, (uint)boundDraw);
                if (scissor)
                {
                    NativeMethods.glEnable(NativeMethods.GL_SCISSOR_TEST);
                }
            }
        }
    }

    public void Dispose()
    {
        // What belongs to a context can only be released with it current; elsewhere it goes with the context.
        if (!_gl.IsCurrent)
        {
            return;
        }

        unsafe
        {
            if (_readFramebuffer != 0)
            {
                uint* names = stackalloc uint[] { _readFramebuffer, _drawFramebuffer };
                _gl.DeleteFramebuffers(2, names);
            }

            _ = _gl.DXCloseDevice(_device);
        }
    }

    private static uint TargetOf(OpenGLTextureTarget kind) =>
        kind == OpenGLTextureTarget.Rectangle
            ? OpenGLFunctions.TextureRectangle
            : NativeMethods.GL_TEXTURE_2D;

    private void Attach(uint target, uint framebuffer, OpenGLTexture texture)
    {
        unsafe
        {
            _gl.BindFramebuffer(target, framebuffer);
            _gl.FramebufferTexture2D(
                target,
                OpenGLFunctions.ColorAttachment0,
                TargetOf(texture.Target),
                texture.Name,
                0
            );
            if (_gl.CheckFramebufferStatus(target) != OpenGLFunctions.FramebufferComplete)
            {
                throw new SpoutException(
                    $"OpenGL texture {texture.Name} cannot be copied from or to in a framebuffer."
                );
            }
        }
    }

    private void Detach(uint target, uint framebuffer, OpenGLTextureTarget kind)
    {
        unsafe
        {
            _gl.BindFramebuffer(target, framebuffer);
            _gl.FramebufferTexture2D(
                target,
                OpenGLFunctions.ColorAttachment0,
                TargetOf(kind),
                0,
                0
            );
        }
    }
}
