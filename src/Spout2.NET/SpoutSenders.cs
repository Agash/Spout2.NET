using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Spout2.NET.Protocol;

namespace Spout2.NET;

/// <summary>The senders on this computer.</summary>
public static class SpoutSenders
{
    /// <summary>Every sender.</summary>
    /// <returns>The senders, sorted by name.</returns>
    public static ImmutableArray<SpoutSenderInfo> GetAll()
    {
        List<string> names = SenderRegistry.GetNames();
        ImmutableArray<SpoutSenderInfo>.Builder senders =
            ImmutableArray.CreateBuilder<SpoutSenderInfo>(names.Count);
        foreach (string name in names)
        {
            if (Find(name) is { } sender)
            {
                senders.Add(sender);
            }
        }

        return senders.DrainToImmutable();
    }

    /// <summary>
    /// The active sender, which receivers follow when they are not given a name: the one that started last, or that
    /// the user chose in a Spout application.
    /// </summary>
    /// <returns>The sender, or null when there is none.</returns>
    public static SpoutSenderInfo? GetActive() =>
        SenderRegistry.GetActive(current: null) is { } name ? Find(name) : null;

    /// <summary>The sender with a name.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The sender, or null when there is none.</returns>
    public static SpoutSenderInfo? Find(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        return SenderRegistry.TryRead(name, out SenderRecord record)
            ? new SpoutSenderInfo(
                name,
                record,
                MemoryShare.IsUsedBy(name, record, MemoryShare.IsEnabled)
            )
            : null;
    }

    /// <summary>Makes a sender the active one.</summary>
    /// <param name="name">The sender's name.</param>
    /// <returns>Whether there is such a sender.</returns>
    public static bool TrySetActive(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        return SenderRegistry.TrySetActive(name);
    }

    /// <summary>
    /// The senders now, and again each time one starts, stops or changes. Spout announces no changes, so its registry
    /// is read at an interval.
    /// </summary>
    /// <param name="interval">The time between two reads.</param>
    /// <param name="timeProvider">The clock the interval runs on, or null for the system's.</param>
    /// <param name="cancellationToken">Ends the sequence.</param>
    /// <returns>The senders, sorted by name, each time they changed.</returns>
    public static IAsyncEnumerable<ImmutableArray<SpoutSenderInfo>> WatchAsync(
        TimeSpan interval,
        TimeProvider? timeProvider = null,
        CancellationToken cancellationToken = default
    )
    {
        // An iterator checks nothing before its first step.
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
        return ReadChangesAsync(interval, timeProvider ?? TimeProvider.System, cancellationToken);
    }

    private static async IAsyncEnumerable<ImmutableArray<SpoutSenderInfo>> ReadChangesAsync(
        TimeSpan interval,
        TimeProvider timeProvider,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        using PeriodicTimer timer = new(interval, timeProvider);
        ImmutableArray<SpoutSenderInfo>? last = null;
        do
        {
            ImmutableArray<SpoutSenderInfo> current = GetAll();
            if (last is not { } known || !current.SequenceEqual(known))
            {
                last = current;
                yield return current;
            }
        } while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
    }
}
