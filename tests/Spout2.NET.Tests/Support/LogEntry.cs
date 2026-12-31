using Microsoft.Extensions.Logging;

namespace Spout2.NET.Tests.Support;

internal sealed record LogEntry(int EventId, LogLevel Level, string Message, Exception? Exception);
