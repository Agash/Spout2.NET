#pragma warning disable IDE0130 // Registrations are in the namespace of IServiceCollection, where they are found without a using directive.
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Spout2.NET;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers Spout with a service collection.</summary>
public static class SpoutServiceCollectionExtensions
{
    /// <summary>
    /// Adds a <see cref="SpoutD3D11Device"/> for the application's senders and receivers, with the container's
    /// <see cref="ILoggerFactory"/> and <see cref="TimeProvider"/>. An application with a graphics device of its own
    /// registers the Spout device for that one instead.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="adapter">The GPU, or null for the system's default one.</param>
    /// <returns>The same collection, for further calls.</returns>
    public static IServiceCollection AddSpout(
        this IServiceCollection services,
        SpoutAdapter? adapter = null
    )
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton(provider =>
            SpoutD3D11Device.Create(
                adapter,
                new SpoutDeviceOptions
                {
                    LoggerFactory = provider.GetService<ILoggerFactory>()
                        ?? NullLoggerFactory.Instance,
                    TimeProvider = provider.GetService<TimeProvider>() ?? TimeProvider.System,
                }
            )
        );
        return services;
    }
}
