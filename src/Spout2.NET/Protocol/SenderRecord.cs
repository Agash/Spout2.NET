using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Spout2.NET.Protocol;

// The 280 bytes every sender keeps in a map named after itself (SharedTextureInfo in SpoutSenderNames.h).
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal readonly struct SenderRecord : IEquatable<SenderRecord>
{
    public const int Size = 280;

    // Bits of PartnerId: the sender copies its frames through CPU memory on their way to the shared texture, or its
    // graphics driver links OpenGL textures to Direct3D ones.
    public const uint CpuSharing = 0x80000000;
    public const uint OpenGLInterop = 0x40000000;

    // The texture's DXGI shared handle: a number that holds for the whole system and fits 32 bits.
    public uint SharedHandle { get; init; }
    public uint Width { get; init; }
    public uint Height { get; init; }
    public uint Format { get; init; }
    public uint Usage { get; init; }
    public DescriptionField Description { get; init; }
    public uint PartnerId { get; init; }

    // Sign-extended, as Windows does with handles that 32-bit programs share.
    public nint Handle => (int)SharedHandle;

    // The usage says nothing about the texture; some senders count frames in it.
    public bool Equals(SenderRecord other)
    {
        DescriptionField own = Description;
        DescriptionField others = other.Description;
        return SharedHandle == other.SharedHandle
            && Width == other.Width
            && Height == other.Height
            && Format == other.Format
            && PartnerId == other.PartnerId
            && ((ReadOnlySpan<byte>)own).SequenceEqual(others);
    }

    public override bool Equals([NotNullWhen(true)] object? obj) =>
        obj is SenderRecord other && Equals(other);

    public override int GetHashCode() =>
        HashCode.Combine(SharedHandle, Width, Height, Format, PartnerId);

    [InlineArray(256)]
    public struct DescriptionField
    {
        private byte _element;
    }
}
