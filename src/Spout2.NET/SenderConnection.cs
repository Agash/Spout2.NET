using Spout2.NET.Direct3D;
using Spout2.NET.Protocol;

namespace Spout2.NET;

// A receiver's hold on one sender.
internal abstract class SenderConnection<TTexture>(
    SpoutSenderInfo info,
    in SenderRecord record,
    TimeProvider time
) : IDisposable
    where TTexture : struct
{
    private readonly SenderRecord _record = record;
    private readonly FrameRate _rate = new(time);
    private readonly FrameCounter _counter = new(info.Name);
    private EventWaitHandle? _sync;

    public SpoutSenderInfo Info { get; } = info;

    // Whether a frame was received.
    public bool HasReceived { get; private set; }

    public double? FramesPerSecond => _rate.PerSecond;

    // The texture that holds the frame while it is taken.
    public abstract FrameTexture<TTexture> Texture { get; }

    // Whether the GPU's work on the texture is ordered with the sender's.
    public abstract bool OrdersGpuWork { get; }

    // Whether a frame came since the last one. One of a sender that does not count them may have.
    public bool HasNewFrame => IsNew(_counter.Read());

    protected long? LastFrame { get; private set; }

    // Whether the name and the record are those the connection was made for.
    public bool IsTo(string name, in SenderRecord record) =>
        Info.Name == name && _record.Equals(record);

    // Takes the frame from the sender, until Exit.
    public abstract AccessResult Enter();

    public abstract void Exit();

    // The number of the frame that was taken, and whether it is a new one.
    public (long? Number, bool IsNew) Count()
    {
        long? count = _counter.Read();
        bool isNew = IsNew(count);
        if (count is long number && !(number <= LastFrame))
        {
            _rate.Count(number - (LastFrame ?? 0));
            LastFrame = number;
        }

        HasReceived = true;
        return (count, isNew);
    }

    // The event the sender signals with each frame, or null while it has none.
    public EventWaitHandle? OpenSync()
    {
        if (_sync is null)
        {
            _ = EventWaitHandle.TryOpenExisting(SpoutName.SyncEvent(Info.Name), out _sync);
        }

        return _sync;
    }

    public virtual void Dispose()
    {
        _sync?.Dispose();
        _counter.Dispose();
    }

    // The first frame a receiver takes is new to it, whatever its number.
    private bool IsNew(long? count) => !HasReceived || count is null || count > LastFrame;
}
