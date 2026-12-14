// Solution: SentinelCore
// Project:   SentinelCore.Security
// File:         SentinelSecurityServiceExtensions.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using Microsoft.Extensions.DependencyInjection;

using SentinelCore.Security.Cryptography;
using SentinelCore.Security.Quarantine;




namespace SentinelCore.Security.Infrastructure.DependencyInjection;





/// <summary>
///     Registers the message-provenance security module. All services are registered as
///     singletons so the replay cache and the quarantine store are shared across every
///     consumer in the process.
/// </summary>
/// <remarks>
///     The quarantine store resolves
///     <see cref="Microsoft.Extensions.Logging.ILogger{TCategoryName}" /> for
///     structured quarantine logging. Key configuration is read from the environment when
///     the registry is constructed, so a malformed key map fails as soon as the module is
///     resolved rather than degrading validation later.
/// </remarks>
public static class SentinelSecurityServiceExtensions
{

    /// <summary>
    ///     Adds the message-provenance security services to the collection.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="configure">Optional configuration of <see cref="SentinelSecurityOptions" />.</param>
    /// <returns>The updated service collection.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="services" /> is <c>null</c>.</exception>
    public static IServiceCollection AddSentinelSecurity(this IServiceCollection services, Action<SentinelSecurityOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        SentinelSecurityOptions options = new();
        configure?.Invoke(options);

        services.AddSingleton(options);

        // One registry instance serves both interfaces: the default-key provider used by
        // legacy callers, and the key-identified registry used by the security service.
        services.AddSingleton<EnvironmentSentinelKeyRegistry>();
        services.AddSingleton<ISentinelKeyRegistry>(provider => provider.GetRequiredService<EnvironmentSentinelKeyRegistry>());
        services.AddSingleton<ISentinelKeyProvider>(provider => provider.GetRequiredService<ISentinelKeyRegistry>());
        services.AddSingleton<ISentinelSecurityService, SentinelSecurityService>();
        services.AddSingleton<IQuarantineStore, SecureQuarantineStore>();

        return services;
    }
}
