namespace Spout2.NET.Tests.Support;

/// <summary>Waits with a limit, so what never happens fails its test.</summary>
internal static class Waits
{
    extension(Task task)
    {
        public Task Within(CancellationToken cancellationToken) =>
            task.WaitAsync(Limit, TimeProvider.System, cancellationToken);
    }

    extension<T>(Task<T> task)
    {
        public Task<T> Within(CancellationToken cancellationToken) =>
            task.WaitAsync(Limit, TimeProvider.System, cancellationToken);
    }

    public static TimeSpan Limit { get; } = TimeSpan.FromSeconds(15);
}
