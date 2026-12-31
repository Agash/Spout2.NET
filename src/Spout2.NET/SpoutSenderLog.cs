using Microsoft.Extensions.Logging;
using Spout2.NET.Direct3D;

namespace Spout2.NET;

// What a sender logs.
internal static partial class SpoutSenderLog
{
    [LoggerMessage(
        EventId = 10,
        Level = LogLevel.Information,
        Message = "Spout sender \"{Name}\" published {Shape} on {AdapterName}"
    )]
    public static partial void Registered(
        this ILogger logger,
        string name,
        FrameShape shape,
        string adapterName
    );

    [LoggerMessage(
        EventId = 11,
        Level = LogLevel.Debug,
        Message = "Spout sender \"{Name}\" changed its shared texture to {Shape}"
    )]
    public static partial void Resized(this ILogger logger, string name, FrameShape shape);

    [LoggerMessage(
        EventId = 12,
        Level = LogLevel.Debug,
        Message = "Spout sender \"{Name}\" dropped a frame: a receiver held the shared texture for Spout's whole timeout"
    )]
    public static partial void Dropped(this ILogger logger, string name);

    [LoggerMessage(
        EventId = 13,
        Level = LogLevel.Warning,
        Message = "Spout sender \"{Name}\" took the shared texture's lock from a process that died holding it"
    )]
    public static partial void SenderTookOver(this ILogger logger, string name);

    [LoggerMessage(
        EventId = 14,
        Level = LogLevel.Warning,
        Message = "Spout sender \"{Name}\" dropped a frame: the shared texture could not be locked for OpenGL"
    )]
    public static partial void DroppedByOpenGL(this ILogger logger, string name);

    [LoggerMessage(
        EventId = 15,
        Level = LogLevel.Information,
        Message = "Spout sender \"{Name}\" left after {Frames} frames"
    )]
    public static partial void Left(this ILogger logger, string name, long frames);
}
