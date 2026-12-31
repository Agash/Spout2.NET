using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Spout2.NET;

/// <summary>What a device and its senders and receivers use of the application.</summary>
public sealed record SpoutDeviceOptions
{
    /// <summary>Gets or initializes where the device, its senders and its receivers log.</summary>
    public ILoggerFactory LoggerFactory { get; init; } = NullLoggerFactory.Instance;

    /// <summary>
    /// Gets or initializes the clock that frames are stamped on and frame rates are measured on. The waits of
    /// <see cref="SpoutReceiver{TTexture}.RunAsync"/> use a Windows timer: they are finer than a clock's timers.
    /// </summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;
}
