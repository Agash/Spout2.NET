using Spout2.NET.Direct3D;

namespace Spout2.NET.Tests.Support;

/// <summary>An application on one graphics API: its Spout device, and textures of its own.</summary>
internal abstract class TestApplication<TTexture> : IDisposable
    where TTexture : struct
{
    public abstract SpoutDevice<TTexture> Device { get; }

    /// <summary>A texture of 8-bit BGRA, which lives as long as the application.</summary>
    public abstract TTexture CreateTexture(int width, int height);

    /// <summary>Puts a picture into a texture, whichever way up the API holds it.</summary>
    public abstract void Write(TTexture texture, ReadOnlySpan<byte> pixels);

    /// <summary>Reads a texture's picture, with the first row at the top.</summary>
    public abstract byte[] Read(TTexture texture);

    /// <summary>A texture with the picture of a frame.</summary>
    public TTexture Draw(uint index, int width, int height)
    {
        TTexture texture = CreateTexture(width, height);
        Write(texture, Picture.Draw(index, width, height));
        return texture;
    }

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing) => Device.Dispose();

    private protected FrameShape ShapeOf(TTexture texture) =>
        Device.Describe(texture, nameof(texture));
}
