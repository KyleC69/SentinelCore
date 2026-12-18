// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         SentinelCoreSettings.cs
// Author: Kyle L. Crowder
// Build Num:  121706



namespace SentinelCore.Contracts.Contracts;





/// <summary>
///     All configurable options exposed to the UI and passed to <c>AddSentinelCore</c>
///     to initialize the library's internal runtime options.
/// </summary>
public sealed class SentinelCoreSettings
{

    // The diagnostics switches live on the runtime settings document's Diagnostics section:
    // see DiagnosticsOptions, the one authority for that fact.

    /// <summary>
    ///     The orchestration pattern used to coordinate agents.
    /// </summary>
    public OrchestrationType OrchestrationType { get; set; }



    /// <summary>
    ///     Safety engine configuration settings.
    /// </summary>
    public SafetyEngineSettings SafetyEngine { get; set; } = new();

    /// <summary>
    ///     Signal whitelist configuration. When <see cref="SignalWhitelistOptions.Enabled" /> is <c>false</c>
    ///     the whitelist component is inert and every signal flows to normal investigation.
    /// </summary>
    public SignalWhitelistOptions SignalWhitelist { get; set; } = new();

    /// <summary>
    ///     Directory containing skill definitions. Deprecated in the new implementation;
    ///     skills are now strongly-typed configuration classes.
    /// </summary>
    public string SkillsDirectory { get; set; } = string.Empty;

    /// <summary>
    ///     SQL Server connection string for persistence.
    /// </summary>
    public string? SqlConnectionString { get; set; }

    /// <summary>
    ///     Model cards keyed by the alias a preset binds through. Every preset resolves its card by alias;
    ///     an entry is a decision, not a default — a preset without a card is a gate condition.
    /// </summary>
    public IDictionary<string, ModelProfile> ModelCards { get; } = new Dictionary<string, ModelProfile>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    ///     The single embedding card. It warrants the platform embedding dimension (1024 components) and
    ///     serves every vector consumer; vectors are compared only within the space this card produces.
    ///     Unset or unusable, the platform degrades — vector capabilities suspend, investigation continues.
    /// </summary>
    public ModelProfile? EmbeddingModel { get; set; }
}
