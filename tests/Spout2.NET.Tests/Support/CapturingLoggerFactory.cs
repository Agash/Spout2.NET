using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Spout2.NET.Tests.Support;

/// <summary>Keeps every entry logged through it.</summary>
internal sealed class CapturingLoggerFactory : ILoggerFactory
{
    private readonly ConcurrentQueue<LogEntry> _entries = new();

    public IReadOnlyCollection<LogEntry> Entries => _entries;

    public LogEntry Single(int eventId) => Entries.Single(entry => entry.EventId == eventId);

    public ILogger CreateLogger(string categoryName) => new Logger(_entries);

    public void AddProvider(ILoggerProvider provider) =>
        throw new NotSupportedException("Entries are only kept here.");

    public void Dispose()
    {
        // Nothing is held but the entries, which tests read after the fact.
    }

    private sealed class Logger(ConcurrentQueue<LogEntry> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) =>
            entries.Enqueue(
                new LogEntry(eventId.Id, logLevel, formatter(state, exception), exception)
            );
    }
}
