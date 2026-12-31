namespace Spout2.NET.Protocol;

// A frame rate as the SDK smooths it: each measurement moves it by 5 %.
internal sealed class FrameRate(TimeProvider time)
{
    private const double Weight = 0.05;

    private long? _last;

    public double? PerSecond { get; private set; }

    // This many frames since the last call; the first call starts the measurement.
    public void Count(long frames)
    {
        long now = time.GetTimestamp();
        if (
            _last is long last
            && time.GetElapsedTime(last, now).TotalSeconds is > 0 and var seconds
        )
        {
            double rate = frames / seconds;
            PerSecond = PerSecond is double known ? known + (Weight * (rate - known)) : rate;
        }

        _last = now;
    }
}
