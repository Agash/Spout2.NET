using System.Buffers.Binary;

namespace Spout2.NET.Tests.Support;

/// <summary>
/// The content of the test frames, 8-bit BGRA with the first row at the top. The SDK peer draws the same
/// (PeerPattern in spout_peer.cpp).
/// </summary>
internal static class Picture
{
    /// <summary>A picture that differs with every frame and position. Its first pixel is the frame's index.</summary>
    public static byte[] Draw(uint index, int width, int height)
    {
        byte[] pixels = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Span<byte> pixel = pixels.AsSpan(((y * width) + x) * 4, 4);
                pixel[0] = (byte)((x * 7) + (index * 29));
                pixel[1] = (byte)((y * 13) + (index * 31));
                pixel[2] = (byte)((x ^ y) + (index * 37));
                pixel[3] = 255;
            }
        }

        BinaryPrimitives.WriteUInt32LittleEndian(pixels, index);
        return pixels;
    }

    public static uint IndexOf(ReadOnlySpan<byte> pixels) =>
        BinaryPrimitives.ReadUInt32LittleEndian(pixels);

    /// <summary>The same picture with its last row first.</summary>
    public static byte[] TurnOver(ReadOnlySpan<byte> pixels, int width)
    {
        byte[] turned = new byte[pixels.Length];
        int row = width * 4;
        for (int start = 0; start < pixels.Length; start += row)
        {
            pixels.Slice(start, row).CopyTo(turned.AsSpan(pixels.Length - row - start));
        }

        return turned;
    }

    /// <summary>The 64-bit FNV-1a hash, which the SDK peer reports of what it received.</summary>
    public static ulong Hash(ReadOnlySpan<byte> pixels)
    {
        ulong hash = 14695981039346656037;
        foreach (byte value in pixels)
        {
            hash = (hash ^ value) * 1099511628211;
        }

        return hash;
    }
}
