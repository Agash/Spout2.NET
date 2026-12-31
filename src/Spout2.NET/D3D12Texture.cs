#pragma warning disable IDE0380 // The modifier makes the callers vouch for what they pass (see the safety notes); the rule only looks at the body.
using System.Runtime.InteropServices;

namespace Spout2.NET;

/// <summary>A Direct3D 12 texture, and the state it is in when it changes hands.</summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct D3D12Texture
{
    /// <summary>Initializes a new instance of the <see cref="D3D12Texture"/> struct.</summary>
    /// <safety>
    /// The pointer is an <c>ID3D12Resource*</c> that stays alive for as long as this value is used and the queue
    /// works on it.
    /// </safety>
    /// <param name="nativePointer">The <c>ID3D12Resource*</c>. No reference is added to it.</param>
    /// <param name="state">The state the resource is in, which a copy leaves it in.</param>
    public unsafe D3D12Texture(
        nint nativePointer,
        D3D12ResourceState state = D3D12ResourceState.Common
    )
    {
        NativePointer = nativePointer;
        State = state;
    }

    /// <summary>Gets the <c>ID3D12Resource*</c>.</summary>
    public nint NativePointer { get; }

    /// <summary>Gets the state the resource is in.</summary>
    public D3D12ResourceState State { get; }
}
