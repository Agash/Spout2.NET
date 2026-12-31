using Microsoft.Extensions.Logging;
using Spout2.NET.Direct3D;

namespace Spout2.NET;

// What a receiver logs.
internal static partial class SpoutReceiverLog
{
    [LoggerMessage(
        EventId = 30,
        Level = LogLevel.Information,
        Message = "Spout receiver connected to sender \"{Name}\": {Shape} on {AdapterName}"
    )]
    public static partial void Connected(
        this ILogger logger,
        string name,
        FrameShape shape,
        string adapterName
    );

    [LoggerMessage(
        EventId = 31,
        Level = LogLevel.Debug,
        Message = "Spout sender \"{Name}\" changed its frames to {Shape}"
    )]
    public static partial void SenderChanged(this ILogger logger, string name, FrameShape shape);

    [LoggerMessage(
        EventId = 32,
        Level = LogLevel.Information,
        Message = "Spout receiver lost sender \"{Name}\""
    )]
    public static partial void Lost(this ILogger logger, string name);

    [LoggerMessage(
        EventId = 33,
        Level = LogLevel.Warning,
        Message = "Spout sender \"{Name}\" shares a texture on another GPU than {AdapterName}; receive it on a device for the adapter SpoutSenderInfo.FindAdapter returns"
    )]
    public static partial void OnOtherAdapter(this ILogger logger, string name, string adapterName);

    [LoggerMessage(
        EventId = 35,
        Level = LogLevel.Error,
        Message = "The texture of Spout sender \"{Name}\" could not be opened (HRESULT {Result:X8})"
    )]
    public static partial void OpenFailed(this ILogger logger, string name, int result);

    [LoggerMessage(
        EventId = 36,
        Level = LogLevel.Debug,
        Message = "Spout sender \"{Name}\" held its frame for Spout's whole timeout; no frame this time"
    )]
    public static partial void Busy(this ILogger logger, string name);

    [LoggerMessage(
        EventId = 37,
        Level = LogLevel.Warning,
        Message = "Spout receiver took the texture lock of sender \"{Name}\" from a process that died holding it"
    )]
    public static partial void ReceiverTookOver(this ILogger logger, string name);

    [LoggerMessage(
        EventId = 38,
        Level = LogLevel.Warning,
        Message = "The texture of Spout sender \"{Name}\" could not be locked for OpenGL; no frame this time"
    )]
    public static partial void NotLockedForOpenGL(this ILogger logger, string name);

    [LoggerMessage(
        EventId = 39,
        Level = LogLevel.Error,
        Message = "Spout receiver for {Sender} stopped on an error"
    )]
    public static partial void RunFailed(this ILogger logger, Exception error, string sender);
}
