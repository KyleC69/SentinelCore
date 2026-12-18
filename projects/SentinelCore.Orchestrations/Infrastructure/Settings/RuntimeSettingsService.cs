// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         RuntimeSettingsService.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;




namespace SentinelCore.Orchestrations.Infrastructure.Settings;





/// <summary>
///     The one reader and writer of runtime settings.
/// </summary>
/// <remarks>
///     <para>
///         Reads are projected from <see cref="IConfiguration" />, which is the authority in
///         force: the same document the host binds, so a saved document and a consumed value
///         cannot diverge. <see cref="SaveDocument" /> validates the candidate in full, writes
///         it, and reloads the configuration root so bound sections publish the new values.
///         There is no second copy: the editor and the consumer read the same configuration.
///     </para>
///     <para>
///         Validation aggregates every <see cref="IValidateOptions{TOptions}" /> failure rather
///         than reporting the first, and a rejected or failed save leaves the previous values in
///         force. The document persists as JSON through an atomic temporary-file write, so a
///         failed write leaves the previous document intact. There is deliberately no
///         database-backed store: settings must load before the Case Flow Engine is reachable,
///         and a database outage must never make settings unreadable.
///     </para>
/// </remarks>
public sealed class RuntimeSettingsService(string settingsFilePath, IConfiguration configuration, IServiceProvider services, ILogger<RuntimeSettingsService> logger)
{
    private readonly IConfiguration _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
    private readonly ILogger<RuntimeSettingsService> _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly IServiceProvider _services = services ?? throw new ArgumentNullException(nameof(services));
    private readonly string _settingsFilePath = settingsFilePath;

    private readonly object _writeGate = new();








    /// <summary>
    ///     Projects the settings currently in force.
    /// </summary>
    /// <returns>A document assembled from the bound configuration sections.</returns>
    public RuntimeSettingsDocument GetCurrentDocument()
    {
        RuntimeSettingsDocument document = new();

        _configuration.GetSection("Orchestration").Bind(document.Orchestration);
        _configuration.GetSection("Diagnostics").Bind(document.Diagnostics);
        _configuration.GetSection("Notifications").Bind(document.Notifications);

        _configuration.GetSection("Rag").Bind(document.Rag);
        _configuration.GetSection("DomainKnowledge").Bind(document.DomainKnowledge);
        _configuration.GetSection("SignalWhitelist").Bind(document.SignalWhitelist);
        _configuration.GetSection("Safety").Bind(document.Safety);
        _configuration.GetSection("Provenance").Bind(document.Provenance);

        return document;
    }








    /// <summary>
    ///     Validates and persists a candidate document, then applies it.
    /// </summary>
    /// <param name="candidate">The complete document to save.</param>
    /// <returns>The outcome; failures are returned, never thrown for operator input.</returns>
    public SettingsSaveResult SaveDocument(RuntimeSettingsDocument candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        List<string> failures = [];

        Validate(_services, candidate.Orchestration, "Orchestration", failures);
        Validate(_services, candidate.Diagnostics, "Diagnostics", failures);
        Validate(_services, candidate.Notifications, "Notifications", failures);
        Validate(_services, candidate.Rag, "Rag", failures);
        Validate(_services, candidate.DomainKnowledge, "DomainKnowledge", failures);
        Validate(_services, candidate.SignalWhitelist, "SignalWhitelist", failures);
        Validate(_services, candidate.Safety, "Safety", failures);
        Validate(_services, candidate.Provenance, "Provenance", failures);

        if (failures.Count > 0)
        {
            return SettingsSaveResult.Rejected(failures);
        }

        // Saves are serialized so two saves from this host cannot interleave or overwrite one another.
        lock (_writeGate)
        {
            try
            {
                PersistDocument(candidate);
                (_configuration as IConfigurationRoot)?.Reload();

                return SettingsSaveResult.Applied();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                _logger.LogError(ex, "Failed to persist the runtime settings document.");

                return SettingsSaveResult.Failed(ex.Message);
            }
        }
    }








    private static void Validate<TOptions>(IServiceProvider services, TOptions candidate, string sectionName, List<string> failures) where TOptions : class
    {
        foreach (IValidateOptions<TOptions> validator in services.GetServices<IValidateOptions<TOptions>>())
        {
            ValidateOptionsResult result = validator.Validate(Options.DefaultName, candidate);

            if (result.Failed && result.Failures is { } messages)
            {
                failures.AddRange(messages.Select(message => $"{sectionName}: {message}"));
            }
        }
    }







    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };







    /// <summary>
    ///     Writes the document atomically: a unique temporary file is written and then replaces
    ///     the current one, so a failed write leaves the previous document intact and two saves
    ///     from this host cannot collide on the same temporary file.
    /// </summary>
    /// <param name="candidate">The validated document to persist.</param>
    private void PersistDocument(RuntimeSettingsDocument candidate)
    {
        string? directory = Path.GetDirectoryName(_settingsFilePath);

        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonSerializer.Serialize(candidate, JsonOptions);
        string tempPath = $"{_settingsFilePath}.{Guid.NewGuid():N}.tmp";

        File.WriteAllText(tempPath, json);
        File.Move(tempPath, _settingsFilePath, true);
    }
}
