using Spout2.NET.Direct3D;
using Spout2.NET.Native;
using Spout2.NET.Protocol;

namespace Spout2.NET;

/// <summary>A sender, as it describes itself to every Spout application.</summary>
public sealed record SpoutSenderInfo
{
    internal SpoutSenderInfo(string name, in SenderRecord record, bool sharesMemory)
    {
        Name = name;
        Width = (int)record.Width;
        Height = (int)record.Height;
        Format = sharesMemory ? MemoryShare.Format : SpoutFormats.FromRecord(record.Format);
        SenderRecord.DescriptionField description = record.Description;
        ExecutablePath = SpoutName.Read(description);
        SharedHandle = sharesMemory ? null : record.Handle;
        CopiesThroughCpu = sharesMemory || (record.PartnerId & SenderRecord.CpuSharing) != 0;
        SupportsOpenGLInterop = (record.PartnerId & SenderRecord.OpenGLInterop) != 0;
    }

    /// <summary>Gets the sender's name.</summary>
    public string Name { get; }

    /// <summary>Gets the width of its frames.</summary>
    public int Width { get; }

    /// <summary>Gets the height of its frames.</summary>
    public int Height { get; }

    /// <summary>Gets the format of its frames.</summary>
    public SpoutFormat Format { get; }

    /// <summary>Gets the path of the sending program, or null when it did not state one.</summary>
    public string? ExecutablePath { get; }

    /// <summary>
    /// Gets the DXGI shared handle of its texture, or null when <see cref="SharesMemory"/> is set. It belongs to the
    /// sender and is not closed.
    /// </summary>
    public nint? SharedHandle { get; }

    /// <summary>
    /// Gets a value indicating whether the sender shares its frames through CPU memory in place of a texture, as Spout
    /// 2.006 does where the graphics driver cannot share textures. A receiver takes them as any others.
    /// </summary>
    public bool SharesMemory => SharedHandle is null;

    /// <summary>
    /// Gets a value indicating whether the frames pass through CPU memory in the sender, which costs it time and
    /// changes nothing for a receiver.
    /// </summary>
    public bool CopiesThroughCpu { get; }

    /// <summary>
    /// Gets a value indicating whether the sender's graphics driver links OpenGL textures to Direct3D ones. Only
    /// OpenGL senders state it.
    /// </summary>
    public bool SupportsOpenGLInterop { get; }

    /// <summary>
    /// The GPU the sender's texture is on, where a receiver has to have its device. Every GPU is tried, which takes
    /// a moment.
    /// </summary>
    /// <returns>
    /// The GPU, or null when the sender is gone or shares through memory, which works on any.
    /// </returns>
    public SpoutAdapter? FindAdapter()
    {
        if (SharedHandle is not nint handle)
        {
            return null;
        }

        foreach (SpoutAdapter adapter in SpoutAdapter.GetAll())
        {
            using var direct3D = D3D11Context.Create(adapter.Luid);
            HResult result = direct3D.TryOpen(handle, out ComPtr<ID3D11Texture2D> texture);
            using (texture)
            {
                if (!result.Failed)
                {
                    return adapter;
                }
            }
        }

        return null;
    }
}
