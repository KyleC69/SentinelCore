// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         JsonRuntimeSettingsStore.cs
// Author: Kyle L. Crowder



using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.Logging;




namespace SentinelCore.Orchestrations.Infrastructure.Settings;





/// <summary>
///     File-backed <see cref="IRuntimeSettingsStore" />. Persists the runtime settings document as
///     JSON and tolerates an absent or corrupt file by reporting it and returning
///     <see langword="null" /> so the host can start on defaults.
/// </summary>
public sealed class JsonRuntimeSettingsStore : IRuntimeSettingsStore
{
    private const string FileName = "runtime-settings.json";

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    private readonly string _filePath;
    private readonly ILogger<JsonRuntimeSettingsStore> _logger;








    /// <summary>
    ///     Creates a store over the given document path.
    /// </summary>
    /// <param name="filePath">The document path, or <see langword="null" /> for the default location.</param>
    /// <param name="logger">The logger for load/save diagnostics.</param>
    public JsonRuntimeSettingsStore(string? filePath, ILogger<JsonRuntimeSettingsStore> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _filePath = string.IsNullOrWhiteSpace(filePath) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SentinelCore", FileName) : filePath;
    }








    /// <summary>
    ///     The path this store reads and writes.
    /// </summary>
    public string FilePath => _filePath;








    /// <inheritdoc />
    public RuntimeSettingsDocument? LoadDocument()
    {
        if (!File.Exists(_filePath))
        {
            return null;
        }

        try
        {
            string json = File.ReadAllText(_filePath);
            RuntimeSettingsDocument? document = JsonSerializer.Deserialize<RuntimeSettingsDocument>(json, JsonOptions);

            if (document is null)
            {
                _logger.LogWarning("The runtime settings document at {Path} deserialized to null; using defaults.", _filePath);
            }

            return document;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Failed to load the runtime settings document from {Path}; using defaults.", _filePath);
            return null;
        }
    }








    /// <inheritdoc />
    public void SaveDocument(RuntimeSettingsDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        string? directory = Path.GetDirectoryName(_filePath);

        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonSerializer.Serialize(document, JsonOptions);

        // A unique temporary name keeps two concurrent saves from colliding on the same temp file.
        string tempPath = $"{_filePath}.{Guid.NewGuid():N}.tmp";

        File.WriteAllText(tempPath, json);
        File.Move(tempPath, _filePath, true);
    }
}
