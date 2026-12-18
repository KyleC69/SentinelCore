// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         RuntimeSettingsServiceExtensions.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using System.Text.Json;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SentinelCore.Contracts.Contracts;
using SentinelCore.Safety;
using SentinelCore.Security;




namespace SentinelCore.Orchestrations.Infrastructure.Settings;





/// <summary>
///     Registers the runtime settings document, its store, its validators, and the service that
///     reads and writes it.
/// </summary>
public static class RuntimeSettingsServiceExtensions
{

    private const string DefaultFileName = "runtime-settings.json";

    /// <summary>
    ///     The environment variable that overrides the settings document path.
    /// </summary>
    public const string SettingsPathVariable = "SENTINEL_SETTINGS_PATH";








    /// <summary>
    ///     Registers the runtime settings store, service, and every section validator.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="path">An explicit document path, or <see langword="null" /> for the default.</param>
    /// <returns>The updated service collection.</returns>
    public static IServiceCollection AddRuntimeSettings(this IServiceCollection services, string? path = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        string resolvedPath = ResolveSettingsPath(path);

        // The resolved path is fixed at registration: one document, one file, one writer.
        services.AddSingleton<RuntimeSettingsService>(sp => new RuntimeSettingsService(resolvedPath, sp.GetRequiredService<IConfiguration>(), sp.GetRequiredService<IServiceProvider>(), sp.GetRequiredService<ILogger<RuntimeSettingsService>>()));

        services.AddSingleton<IValidateOptions<OrchestrationOptions>, OrchestrationOptionsValidator>();
        services.AddSingleton<IValidateOptions<RagSearchOptions>, RagSearchOptionsValidator>();
        services.AddSingleton<IValidateOptions<DomainKnowledgeOptions>, DomainKnowledgeOptionsValidator>();
        services.AddSingleton<IValidateOptions<SafetyEngineOptions>, SafetyEngineOptionsValidator>();
        services.AddSingleton<IValidateOptions<SentinelSecurityOptions>, SentinelSecurityOptionsValidator>();
        services.AddSingleton<IValidateOptions<SignalWhitelistOptions>, SignalWhitelistOptionsValidator>();

        return services;
    }








    /// <summary>
    ///     Adds the runtime settings document to the configuration pipeline. Call this after the
    ///     host's default sources so the document wins over host defaults, and before the container
    ///     is built.
    /// </summary>
    /// <param name="builder">The configuration builder.</param>
    /// <param name="path">An explicit document path, or <see langword="null" /> for the default.</param>
    /// <returns>The updated configuration builder.</returns>
    public static IConfigurationBuilder AddRuntimeSettingsFile(this IConfigurationBuilder builder, string? path = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        string resolvedPath = ResolveSettingsPath(path);

        // A missing document is fine; a corrupt one must not stop the host. The file provider throws
        // on malformed JSON, so an unreadable document is moved aside for diagnosis and the host
        // continues on defaults.
        if (File.Exists(resolvedPath))
        {
            try
            {
                using JsonDocument document = JsonDocument.Parse(File.ReadAllText(resolvedPath));
            }
            catch (JsonException)
            {
                string quarantined = resolvedPath + ".invalid";
                File.Move(resolvedPath, quarantined, true);
            }
        }

        return builder.AddJsonFile(resolvedPath, true, false);
    }








    /// <summary>
    ///     Resolves the settings document path: explicit override, then
    ///     <see cref="SettingsPathVariable" />, then the per-user application data directory.
    /// </summary>
    /// <param name="overridePath">An explicit path, or <see langword="null" />.</param>
    /// <returns>The absolute document path.</returns>
    public static string ResolveSettingsPath(string? overridePath = null)
    {
        if (!string.IsNullOrWhiteSpace(overridePath))
        {
            return overridePath;
        }

        string? fromEnvironment = Environment.GetEnvironmentVariable(SettingsPathVariable);

        if (!string.IsNullOrWhiteSpace(fromEnvironment))
        {
            return fromEnvironment;
        }

        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SentinelCore", DefaultFileName);
    }
}
