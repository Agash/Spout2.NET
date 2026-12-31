using Spout2.NET.Direct3D;
using Spout2.NET.Tests.Native;
using Library = Spout2.NET.Native.NativeMethods;

namespace Spout2.NET.Tests.Support;

/// <summary>An OpenGL application, which lives on the thread that made it.</summary>
internal sealed class OpenGLApplication : TestApplication<OpenGLTexture>
{
    // SAFETY: the context is current, and the buffers hold as many pixels as the textures.
    private const uint Rgba8 = 0x8058;
    private const uint Bgra = 0x80E1;

    public OpenGLApplication()
    {
        Context = new OpenGLContext();
        SpoutException refusal;
        try
        {
            Device = SpoutOpenGLDevice.FromCurrentContext();
            return;
        }
        catch (SpoutException error)
        {
            refusal = error;
        }

        string? renderer = OpenGLContext.Renderer;
        Context.Dispose();
        throw new AssertInconclusiveException(
            $"OpenGL on {renderer} does not share with Direct3D.",
            refusal
        );
    }

    public OpenGLContext Context { get; }

    public override SpoutOpenGLDevice Device { get; }

    /// <summary>A texture whose first row is the bottom of the picture, as is usual in OpenGL.</summary>
    public override OpenGLTexture CreateTexture(int width, int height)
    {
        unsafe
        {
            uint name;
            Library.glGenTextures(1, &name);
            Library.glBindTexture(NativeMethods.GL_TEXTURE_2D, name);
            NativeMethods.glTexParameteri(
                NativeMethods.GL_TEXTURE_2D,
                NativeMethods.GL_TEXTURE_MIN_FILTER,
                NativeMethods.GL_NEAREST
            );
            NativeMethods.glTexImage2D(
                NativeMethods.GL_TEXTURE_2D,
                0,
                (int)Rgba8,
                width,
                height,
                0,
                Bgra,
                NativeMethods.GL_UNSIGNED_BYTE,
                pixels: null
            );
            Library.glBindTexture(NativeMethods.GL_TEXTURE_2D, 0);
            return new OpenGLTexture(name);
        }
    }

    public override void Write(OpenGLTexture texture, ReadOnlySpan<byte> pixels)
    {
        FrameShape shape = ShapeOf(texture);
        byte[] rows = texture.IsTopDown ? pixels.ToArray() : Picture.TurnOver(pixels, shape.Width);
        Library.glBindTexture(NativeMethods.GL_TEXTURE_2D, texture.Name);
        unsafe
        {
            fixed (byte* data = rows)
            {
                NativeMethods.glTexSubImage2D(
                    NativeMethods.GL_TEXTURE_2D,
                    0,
                    0,
                    0,
                    shape.Width,
                    shape.Height,
                    Bgra,
                    NativeMethods.GL_UNSIGNED_BYTE,
                    data
                );
            }
        }

        Library.glBindTexture(NativeMethods.GL_TEXTURE_2D, 0);
    }

    public override byte[] Read(OpenGLTexture texture)
    {
        FrameShape shape = ShapeOf(texture);
        byte[] rows = new byte[shape.PixelsLength(shape.RowLength)];
        Library.glBindTexture(NativeMethods.GL_TEXTURE_2D, texture.Name);
        unsafe
        {
            fixed (byte* data = rows)
            {
                NativeMethods.glGetTexImage(
                    NativeMethods.GL_TEXTURE_2D,
                    0,
                    Bgra,
                    NativeMethods.GL_UNSIGNED_BYTE,
                    data
                );
            }
        }

        Library.glBindTexture(NativeMethods.GL_TEXTURE_2D, 0);
        return texture.IsTopDown ? rows : Picture.TurnOver(rows, shape.Width);
    }

    // The textures go with the context.
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Context.Dispose();
    }
}
