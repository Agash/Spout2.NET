using Microsoft.Extensions.Logging;

namespace Spout2.NET;

// What a device logs.
internal static partial class SpoutDeviceLog
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Debug,
        Message = "Spout device for {Texture} on {AdapterName} (LUID {AdapterLuid:X16})"
    )]
    public static partial void Created(
        this ILogger logger,
        string texture,
        string adapterName,
        long adapterLuid
    );
}
