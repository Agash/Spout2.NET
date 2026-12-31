using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Spout2.NET.Direct3D;
using Spout2.NET.Protocol;

namespace Spout2.NET;

/// <summary>
/// Shares frames with every Spout application on this computer. Other applications see the sender from its first frame
/// until it is disposed.
/// </summary>
/// <typeparam name="TTexture">The textures of the device's graphics API.</typeparam>
/// <remarks>Use a sender from one thread at a time.</remarks>
public sealed class SpoutSender<TTexture> : IDisposable
    where TTexture : struct
{
    private readonly SpoutDevice<TTexture> _device;
    private readonly SpoutSenderOptions _options;
    private readonly ILogger _logger;
    private readonly NamedMutexAccess _access;
    private readonly FrameRate _rate;
    private Publication? _publication;
    private DataBuffer? _metadata;

    // The texture receivers have, and the one for the next frame when that has another shape.
    private FrameTexture<TTexture>? _shared;
    private FrameTexture<TTexture>? _next;

    // The open frame, whose number the application's copies of it carry.
    private long _opened;
    private bool _isOpen;
    private int _thread;
    private bool _disposed;

    internal SpoutSender(SpoutDevice<TTexture> device, string name, SpoutSenderOptions options)
    {
        SpoutName.Validate(name);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MetadataCapacity);
        if (SenderRegistry.Contains(name))
        {
            throw new SpoutException($"There is a Spout sender named \"{name}\" already.");
        }

        Name = name;
        _device = device;
        _options = options;
        _logger = device.Options.LoggerFactory.CreateLogger("Spout2.NET.SpoutSender");
        _rate = new FrameRate(device.Options.TimeProvider);
        _access = new NamedMutexAccess(name);
    }

    /// <summary>Gets the name other applications see.</summary>
    public string Name { get; }

    /// <summary>Gets the sender as other applications see it, or null before its first frame.</summary>
    public SpoutSenderInfo? Info { get; private set; }

    /// <summary>Gets how many frames the sender has published.</summary>
    public long FramesPublished { get; private set; }

    /// <summary>Gets the rate it publishes at, smoothed, or null before its second frame.</summary>
    public double? FramesPerSecond => _rate.PerSecond;

    // ! A frame opens with one of them.
    private FrameTexture<TTexture> Current => (_next ?? _shared)!;

    /// <summary>Publishes a copy of a texture, made on the GPU.</summary>
    /// <param name="texture">
    /// A texture of the device with one mip level and no multisampling. A sender from OpenGL shares it as 8-bit BGRA.
    /// </param>
    /// <returns>
    /// Whether it was published. A frame is dropped when a receiver holds the shared texture for longer than 67 ms.
    /// </returns>
    [SuppressMessage(
        "Reliability",
        "CA2000",
        Justification = "A frame that was not opened is empty and holds nothing."
    )]
    public bool TrySend(TTexture texture)
    {
        ThrowIfUnusable();
        if (
            !TryOpenFrame(
                _device.Describe(texture, nameof(texture)),
                out SpoutSenderFrame<TTexture> frame
            )
        )
        {
            return false;
        }

        using (frame)
        {
            _device.Copy(texture, frame.Texture);
            frame.Publish();
        }

        return true;
    }

    /// <summary>Publishes a frame from CPU memory.</summary>
    /// <param name="pixels">The frame's rows, the top one first.</param>
    /// <param name="width">The frame's width.</param>
    /// <param name="height">The frame's height.</param>
    /// <param name="format">The frame's format.</param>
    /// <param name="stride">
    /// The bytes from one row to the next, or null when they follow each other without padding.
    /// </param>
    /// <returns>
    /// Whether it was published. A frame is dropped when a receiver holds the shared texture for longer than 67 ms.
    /// </returns>
    public bool TrySendPixels(
        ReadOnlySpan<byte> pixels,
        int width,
        int height,
        SpoutFormat format,
        int? stride = null
    )
    {
        ThrowIfUnusable();
        var shape = FrameShape.Checked(width, height, format);
        int rowStride = stride ?? shape.RowLength;
        int length = shape.PixelsLength(rowStride);
        if (pixels.Length < length)
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A frame of {shape} at a stride of {rowStride} has {length} bytes; there are {pixels.Length}."
                ),
                nameof(pixels)
            );
        }

        if (!TryEnter())
        {
            return false;
        }

        try
        {
            Prepare(shape);
            _device.Direct3D.Write(pixels, rowStride, Current.Direct3D);
            _device.Direct3D.Finish();
            Publish();
            return true;
        }
        finally
        {
            _access.Exit();
        }
    }

    /// <summary>
    /// Opens the shared texture to render the next frame into, with no copy. Receivers wait until the frame is
    /// published or disposed.
    /// </summary>
    /// <param name="width">The frame's width.</param>
    /// <param name="height">The frame's height.</param>
    /// <param name="format">The frame's format.</param>
    /// <param name="frame">The frame, which ends on the thread that began it.</param>
    /// <returns>Whether it was opened: a receiver can hold the texture for longer than 67 ms.</returns>
    public bool TryBeginFrame(
        int width,
        int height,
        SpoutFormat format,
        out SpoutSenderFrame<TTexture> frame
    )
    {
        ThrowIfUnusable();
        return TryOpenFrame(FrameShape.Checked(width, height, format), out frame);
    }

    /// <summary>
    /// Publishes data beside the frames, which stays until the next call. Spout applications put text there, JSON for
    /// example, in UTF-8.
    /// </summary>
    /// <param name="data">
    /// The data: at most <see cref="SpoutSenderOptions.MetadataCapacity"/> bytes. Spout does not carry its length, and
    /// ends shorter data with a NUL.
    /// </param>
    public void WriteMetadata(ReadOnlySpan<byte> data)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _metadata ??= DataBuffer.Create(Name, _options.MetadataCapacity);
        _metadata.Write(data);
    }

    /// <summary>Withdraws the sender.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        End(_opened, publish: false);
        _disposed = true;
        if (_publication is not null)
        {
            SenderRegistry.Release(Name);
            _logger.Left(Name, FramesPublished);
        }

        _metadata?.Dispose();
        _publication?.Dispose();
        _next?.Dispose();
        _shared?.Dispose();
        _access.Dispose();
    }

    // The texture of the open frame.
    internal TTexture TextureOf(long frame) =>
        IsOpen(frame)
            ? Current.View.Texture
            : throw new InvalidOperationException("The frame has ended.");

    internal bool IsOpen(long frame) => _isOpen && _opened == frame;

    // Ends the frame, unless it has ended.
    internal void End(long frame, bool publish)
    {
        if (!IsOpen(frame))
        {
            return;
        }

        ThreadOwnership.Require(_thread);
        _isOpen = false;
        try
        {
            if (publish)
            {
                _device.Finish(Current.View);
                Publish();
            }
            else
            {
                Current.View.Unlock();
            }
        }
        finally
        {
            _access.Exit();
        }
    }

    private bool TryOpenFrame(FrameShape shape, out SpoutSenderFrame<TTexture> frame)
    {
        frame = default;
        if (!TryEnter())
        {
            return false;
        }

        bool opened = false;
        try
        {
            Prepare(shape);
            opened = Current.View.TryLock();
            if (!opened)
            {
                _logger.DroppedByOpenGL(Name);
                return false;
            }
        }
        finally
        {
            if (!opened)
            {
                _access.Exit();
            }
        }

        _isOpen = true;
        _thread = Environment.CurrentManagedThreadId;
        frame = new SpoutSenderFrame<TTexture>(this, ++_opened, shape);
        return true;
    }

    // Has a texture for the frame. Receivers keep the one before until the frame is published.
    private void Prepare(FrameShape shape)
    {
        if (_next is not null && _next.Shape != shape)
        {
            _next.Dispose();
            _next = null;
        }

        if (_next is null && _shared?.Shape != shape)
        {
            _next = FrameTexture<TTexture>.CreateShared(_device, shape, _options.ShaderWritable);
        }
    }

    // Announces the frame, whose GPU work has finished, with Spout's lock held.
    private void Publish()
    {
        bool isFirst = _publication is null;
        _publication ??= new Publication(Name, _options.SignalFrameSync);
        if (_next is { } next)
        {
            _shared?.Dispose();
            _shared = next;
            _next = null;
            SenderRecord.DescriptionField description = default;
            SpoutName.WriteDescription(Environment.ProcessPath ?? string.Empty, description);
            SenderRecord record = new()
            {
                SharedHandle = (uint)next.SharedHandle,
                Width = (uint)next.Shape.Width,
                Height = (uint)next.Shape.Height,
                Format = (uint)next.Shape.Format,
                Description = description,
                PartnerId = _device.PartnerId,
            };
            _publication.Write(record);
            Info = new SpoutSenderInfo(Name, record, sharesMemory: false);
            if (isFirst)
            {
                _logger.Registered(Name, next.Shape, _device.Adapter.Name);
            }
            else
            {
                _logger.Resized(Name, next.Shape);
            }
        }

        FramesPublished++;
        _rate.Count(1);
        _publication.Announce();
    }

    private bool TryEnter()
    {
        switch (_access.Enter())
        {
            case AccessResult.Busy:
                _logger.Dropped(Name);
                return false;
            case AccessResult.TakenOver:
                _logger.SenderTookOver(Name);
                return true;
            default:
                return true;
        }
    }

    private void ThrowIfUnusable()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_isOpen)
        {
            throw new InvalidOperationException("A frame is open; publish or dispose it first.");
        }
    }

    // What other applications see of the sender.
    private sealed class Publication : IDisposable
    {
        private readonly SharedMemory _record;
        private readonly FrameCounter _counter;
        private readonly EventWaitHandle? _sync;

        public Publication(string name, bool signalsFrameSync)
        {
            // The map comes first: a name without one is taken out of the registry.
            _record = SharedMemory.CreateOrOpen(name, SenderRecord.Size);
            try
            {
                SenderRegistry.Register(name);
            }
            catch
            {
                _record.Dispose();
                throw;
            }

            _counter = new FrameCounter(name);
            _sync = signalsFrameSync
                ? new EventWaitHandle(
                    initialState: false,
                    EventResetMode.AutoReset,
                    SpoutName.SyncEvent(name)
                )
                : null;
        }

        public void Write(in SenderRecord record)
        {
            using SharedMemory.Lock held = _record.Acquire();
            if (!held.IsHeld)
            {
                throw new SpoutException("The sender's entry in Spout's registry is busy.");
            }

            // SAFETY: a record is plain numbers and bytes, without padding.
            unsafe
            {
                MemoryMarshal.Write(held.Bytes, record);
            }
        }

        public void Announce()
        {
            _counter.Publish();
            _ = _sync?.Set();
        }

        public void Dispose()
        {
            _sync?.Dispose();
            _counter.Dispose();
            _record.Dispose();
        }
    }
}
