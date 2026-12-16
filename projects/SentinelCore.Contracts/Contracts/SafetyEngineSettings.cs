// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         SafetyEngineSettings.cs
// Author: Kyle L. Crowder
// Build Num:  121512



namespace SentinelCore.Contracts.Contracts;





/// <summary>
///     Configuration options for the Safety Engine.
/// </summary>
public sealed class SafetyEngineSettings
{

    /// <summary>
    ///     Custom message to return when a prompt is blocked.
    /// </summary>
    public string? BlockedResponseMessage { get; set; }

    /// <summary>
    ///     Custom blocklist regex patterns.
    /// </summary>
    public IReadOnlyList<string> CustomBlocklistPatterns { get; set; } = Array.Empty<string>();

    /// <summary>
    ///     Custom blocklist terms to use in addition to the default rules.
    /// </summary>
    public IReadOnlyList<string> CustomBlocklistTerms { get; set; } = Array.Empty<string>();

    /// <summary>
    ///     Whether to stop evaluating rules as soon as one returns a block action.
    /// </summary>
    public bool StopOnFirstBlock { get; set; } = true;

    /// <summary>
    ///     Whether to treat rule evaluation errors as blocks (fail-safe).
    /// </summary>
    public bool TreatRuleErrorsAsBlocks { get; set; } = true;

    /// <summary>
    ///     Score threshold above which a warning is escalated to human review.
    ///     Warnings with High or Critical severity are escalated regardless of score.
    /// </summary>
    public int WarningEscalationScoreThreshold { get; set; } = 10;
}