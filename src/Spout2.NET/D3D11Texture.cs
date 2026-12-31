#pragma warning disable IDE0380 // The modifier makes the callers vouch for what they pass (see the safety notes); the rule only looks at the body.
namespace Spout2.NET;

/// <summary>A Direct3D 11 texture.</summary>
public readonly record struct D3D11Texture
{
    /// <summary>Initializes a new instance of the <see cref="D3D11Texture"/> struct.</summary>
    /// <safety>
    /// The pointer is an <c>ID3D11Texture2D*</c> that stays alive for as long as this value is used.
    /// </safety>
    /// <param name="nativePointer">The <c>ID3D11Texture2D*</c>. No reference is added to it.</param>
    public unsafe D3D11Texture(nint nativePointer) => NativePointer = nativePointer;

    /// <summary>Gets the <c>ID3D11Texture2D*</c>.</summary>
    public nint NativePointer { get; }
}
