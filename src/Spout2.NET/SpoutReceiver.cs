using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Spout2.NET.Direct3D;
using Spout2.NET.Native;
using Spout2.NET.Protocol;

namespace Spout2.NET;

/// <summary>
/// Receives the frames of a Spout sender. It follows the sender when it starts, stops or changes its size, and the active
/// sender when it was given no name.
/// </summary>
/// <typeparam name="TTexture">The textures of the device's graphics API.</typeparam>
/// <remarks>Use a receiver from one thread at a time, and not beside <see cref="RunAsync"/>.</remarks>
public sealed class SpoutReceiver<TTexture> : IDisposable
    where TTexture : struct
{
    private readonly SpoutDevice<TTexture> _device;
    private readonly SpoutReceiverOptions _options;
    private readonly ILogger _logger;
    private readonly TexturePool<TTexture> _pool;
    private readonly CancellationTokenSource _disposing = new();
    private SenderConnection<TTexture>? _connection;

    // The sender last found on another GPU, so that it is logged once.
    private string? _refused;

    // Whether the sender's texture may be the empty one of a sender that shares through memory (MemoryShare).
    private bool _mayShareMemory;

    // The open frame, whose number the application's copies of it carry.
    private long _opened;
    private bool _isOpen;
    private int _thread;
    private Thread? _runner;
    private bool _disposed;

    internal SpoutReceiver(SpoutDevice<TTexture> device, SpoutReceiverOptions options)
    {
        if (options.SenderName is { } name)
        {
            SpoutName.Validate(name);
        }

        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.PollInterval, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
            options.UncountedFrameInterval,
            TimeSpan.Zero
        );
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
            options.ReconnectInterval,
            TimeSpan.Zero
        );
        _device = device;
        _options = options;
        _logger = device.Options.LoggerFactory.CreateLogger("Spout2.NET.SpoutReceiver");
        _pool = new TexturePool<TTexture>(device);
    }

    /// <summary>Gets what the receiver found when it last looked for its sender.</summary>
    public SpoutReceiverState State { get; private set; }

    /// <summary>Gets the sender the receiver is connected to, or null.</summary>
    public SpoutSenderInfo? Sender => _connection?.Info;

    /// <summary>
    /// Gets the rate the sender publishes at, smoothed, or null while it is not known: the receiver has seen fewer than
    /// two frames, or the sender does not count them.
    /// </summary>
    public double? SenderFramesPerSecond => _connection?.FramesPerSecond;

    /// <summary>
    /// Gets a value indicating whether <see cref="TryReceive"/> may find a new frame, which costs far less to ask than
    /// to receive. It is true while there is no sender, and for one that does not count its frames.
    /// </summary>
    public bool HasNewFrame => _connection?.HasNewFrame ?? true;

    /// <summary>
    /// Takes the sender's current frame, new or not. The sender waits until the frame is disposed, and drops frames
    /// after 67 ms.
    /// </summary>
    /// <param name="frame">The frame, which ends on the thread that took it.</param>
    /// <returns>
    /// Whether there is one: <see cref="State"/> says whether the sender is missing or on another GPU. A connected
    /// sender can also hold its texture for longer than 67 ms.
    /// </returns>
    /// <exception cref="SpoutException">The sender's texture cannot be opened.</exception>
    public bool TryReceive(out SpoutFrame<TTexture> frame)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_isOpen)
        {
            throw new InvalidOperationException("A frame is open; dispose it first.");
        }

        frame = default;
        if (Connect() is not { } connection || !TryEnter(connection))
        {
            return false;
        }

        bool opened = false;
        try
        {
            FrameTexture<TTexture> texture = connection.Texture;
            if (connection.OrdersGpuWork && !_device.IsOrderedWithDirect3D11)
            {
                // The lock ordered the sender's work before Direct3D 11's, and the application's API waits for
                // neither.
                _device.Direct3D.Finish();
            }

            opened = texture.View.TryLock();
            if (!opened)
            {
                _logger.NotLockedForOpenGL(connection.Info.Name);
                return false;
            }

            bool changed = !connection.HasReceived;
            (long? number, bool isNew) = connection.Count();
            TimeProvider time = _device.Options.TimeProvider;
            _isOpen = true;
            _thread = Environment.CurrentManagedThreadId;
            frame = new SpoutFrame<TTexture>(
                this,
                ++_opened,
                new FrameFacts(
                    connection.Info,
                    texture.Shape,
                    number,
                    time.GetElapsedTime(0, time.GetTimestamp())
                ),
                isNew,
                changed
            );
            return true;
        }
        finally
        {
            if (!opened)
            {
                connection.Exit();
            }
        }
    }

    /// <summary>
    /// Receives every new frame on a thread of its own, until it is cancelled. It waits for the sender when there is
    /// none, and follows it from there.
    /// </summary>
    /// <remarks>An OpenGL context is current on one thread, so a receiver for OpenGL uses <see cref="TryReceive"/>.</remarks>
    /// <param name="handler">
    /// Takes each frame. The sender waits while it runs, so work that takes long uses
    /// <see cref="SpoutFrame{TTexture}.Copy"/>.
    /// </param>
    /// <param name="cancellationToken">Ends the reception.</param>
    /// <returns>
    /// A task that ends as cancelled, by the token or by disposing the receiver, or with the exception of the handler.
    /// </returns>
    public Task RunAsync(
        SpoutFrameHandler<TTexture> handler,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(handler);
        ObjectDisposedException.ThrowIf(_disposed, this);
        TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Thread runner = new(() => Run(handler, completion, cancellationToken))
        {
            IsBackground = true,
            Name = "Spout receiver",
        };
        if (Interlocked.CompareExchange(ref _runner, runner, comparand: null) is not null)
        {
            throw new InvalidOperationException("The receiver is running.");
        }

        runner.Start();
        return completion.Task;
    }

    /// <summary>
    /// Reads the data the sender publishes beside its frames. Spout does not carry its length: what the sender wrote
    /// ends at the first NUL when it is text, and fills the buffer otherwise.
    /// </summary>
    /// <param name="destination">
    /// Receives the sender's buffer, cut to this length. The Spout SDK's senders decide on its size.
    /// </param>
    /// <param name="bytesWritten">The bytes that were read.</param>
    /// <returns>Whether a connected sender publishes data.</returns>
    public bool TryReadMetadata(Span<byte> destination, out int bytesWritten)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        bytesWritten = 0;
        return _connection is { } connection
            && DataBuffer.TryRead(connection.Info.Name, destination, out bytesWritten);
    }

    /// <summary>
    /// Leaves the sender. It ends <see cref="RunAsync"/> and waits for its handler to return, unless the handler is
    /// what calls it.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposing.Cancel();
        if (_runner is { } runner && runner != Thread.CurrentThread)
        {
            runner.Join();
        }

        End(_opened);
        _disposed = true;
        Disconnect();
        _pool.Dispose();
        _disposing.Dispose();
    }

    // The open frame's texture.
    internal FrameTexture<TTexture> TextureOf(long frame) =>
        _isOpen && _opened == frame && _connection is { } connection
            ? connection.Texture
            : throw new InvalidOperationException("The frame has ended.");

    // Copies the open frame to a texture of the receiver's.
    internal SpoutFrameCopy<TTexture> Copy(long frame, FrameFacts facts)
    {
        FrameTexture<TTexture> source = TextureOf(frame);
        FrameTexture<TTexture> copy = _pool.Rent(source.Shape);
        try
        {
            source.CopyTo(copy);
            return new SpoutFrameCopy<TTexture>(_device, _pool, copy, facts);
        }
        catch
        {
            copy.Dispose();
            throw;
        }
    }

    // Ends the frame, unless it has ended.
    internal void End(long frame)
    {
        if (!_isOpen || _opened != frame)
        {
            return;
        }

        ThreadOwnership.Require(_thread);
        _isOpen = false;

        // ! A frame is open on a connection.
        SenderConnection<TTexture> connection = _connection!;
        try
        {
            // What the application reads and copies is finished before the sender writes again.
            _device.Release(connection.Texture.View, connection.OrdersGpuWork);
        }
        finally
        {
            connection.Exit();
        }
    }

    // The connection to the sender as it is now, or null, with the reason in State.
    private SenderConnection<TTexture>? Connect()
    {
        string? name = _options.SenderName ?? SenderRegistry.GetActive(Sender?.Name);
        if (name is null || !SenderRegistry.TryRead(name, out SenderRecord record))
        {
            if (Sender is { } lost)
            {
                _logger.Lost(lost.Name);
            }

            Disconnect();
            State = SpoutReceiverState.NoSender;
            _refused = null;
            return null;
        }

        if (
            _connection is { } current
            && current.IsTo(name, record)
            && !(_mayShareMemory && MemoryShare.IsUsedBy(name, record, isEnabled: true))
        )
        {
            return current;
        }

        string? previous = Sender?.Name;
        Disconnect();
        _connection = Open(name, record);
        if (_connection is not { } connection)
        {
            State = SpoutReceiverState.OtherAdapter;
            if (_refused != name)
            {
                _refused = name;
                _logger.OnOtherAdapter(name, _device.Adapter.Name);
            }

            return null;
        }

        State = SpoutReceiverState.Connected;
        _refused = null;
        if (previous == name)
        {
            _logger.SenderChanged(name, connection.Texture.Shape);
        }
        else
        {
            _logger.Connected(name, connection.Texture.Shape, _device.Adapter.Name);
        }

        return connection;
    }

    // A connection to the sender, or null when its texture is on another GPU.
    private SenderConnection<TTexture>? Open(string name, in SenderRecord record)
    {
        bool memoryShare = MemoryShare.IsEnabled;
        bool sharesMemory = MemoryShare.IsUsedBy(name, record, memoryShare);
        _mayShareMemory = memoryShare && !sharesMemory;
        SpoutSenderInfo info = new(name, record, sharesMemory);
        if (sharesMemory)
        {
            return new MemoryConnection<TTexture>(_device, info, record);
        }

        HResult result = _device.Direct3D.TryOpen(
            record.Handle,
            out ComPtr<ID3D11Texture2D> texture
        );
        if (!result.Failed)
        {
            return new TextureConnection<TTexture>(_device, info, record, texture);
        }

        if (result.Value == NativeMethods.E_INVALIDARG)
        {
            return null;
        }

        State = SpoutReceiverState.NoSender;
        _logger.OpenFailed(name, result.Value);
        throw new SpoutException(
            $"The texture of the Spout sender \"{name}\" cannot be opened.",
            result.ToException()
        );
    }

    private bool TryEnter(SenderConnection<TTexture> connection)
    {
        switch (connection.Enter())
        {
            case AccessResult.Busy:
                _logger.Busy(connection.Info.Name);
                return false;
            case AccessResult.TakenOver:
                _logger.ReceiverTookOver(connection.Info.Name);
                return true;
            default:
                return true;
        }
    }

    private void Disconnect()
    {
        _connection?.Dispose();
        _connection = null;
    }

    [SuppressMessage(
        "Design",
        "CA1031",
        Justification = "An exception that leaves a thread ends the process, so the task reports it."
    )]
    private void Run(
        SpoutFrameHandler<TTexture> handler,
        TaskCompletionSource completion,
        CancellationToken cancellationToken
    )
    {
        try
        {
            using var stopping = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                _disposing.Token
            );
            using HighResolutionTimer timer = new();
            while (!stopping.IsCancellationRequested)
            {
                WaitForNext(timer, Deliver(handler), stopping.Token);
            }

            _runner = null;
            _ = completion.TrySetCanceled(
                cancellationToken.IsCancellationRequested ? cancellationToken : stopping.Token
            );
        }
        catch (Exception error)
        {
            _logger.RunFailed(error, _options.SenderName ?? "the active sender");
            _runner = null;
            _ = completion.TrySetException(error);
        }
    }

    // Hands the handler a frame, if there is a new one.
    [SuppressMessage(
        "Reliability",
        "CA2000",
        Justification = "A frame that was not opened is empty and holds nothing."
    )]
    private Delivery Deliver(SpoutFrameHandler<TTexture> handler)
    {
        if (!HasNewFrame || !TryReceive(out SpoutFrame<TTexture> frame))
        {
            return Delivery.None;
        }

        using (frame)
        {
            if (!frame.IsNew)
            {
                return Delivery.None;
            }

            handler(in frame);
            return frame.Number is null ? Delivery.Uncounted : Delivery.Counted;
        }
    }

    // Waits until the next frame may be there.
    private void WaitForNext(
        HighResolutionTimer timer,
        Delivery last,
        CancellationToken cancellationToken
    )
    {
        if (last == Delivery.Counted || cancellationToken.IsCancellationRequested)
        {
            return;
        }

        if (
            last == Delivery.None
            && _options.WaitForFrameSync
            && _connection?.OpenSync() is { } sync
        )
        {
            HighResolutionTimer.WaitAny(
                sync.SafeWaitHandle,
                cancellationToken.WaitHandle.SafeWaitHandle,
                _options.ReconnectInterval
            );
            return;
        }

        TimeSpan interval = _connection is null
            ? _options.ReconnectInterval
            : _options.PollInterval;
        timer.Wait(
            last == Delivery.Uncounted ? _options.UncountedFrameInterval : interval,
            cancellationToken.WaitHandle.SafeWaitHandle
        );
    }
}
