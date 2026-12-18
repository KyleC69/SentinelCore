// Solution: SentinelCore
// Project:   SentinelCore.Safety
// File:         SafetyEngineOptions.cs
// Author: Kyle L. Crowder
// Build Num:  121706



namespace SentinelCore.Safety;





/// <summary>
///     Runtime options for the inbound safety rule engine. This is the only safety options type:
///     the engine, its rules, and the executors that stamp safety metadata all read it.
/// </summary>
public sealed record SafetyEngineOptions
{
    /// <summary>
    ///     Optional custom message to return when a prompt is blocked.
    ///     If <c>null</c>, a default message including the evaluation summary is used.
    /// </summary>
    public string? BlockedResponseMessage { get; init; }

    /// <summary>
    ///     Custom blocklist regex patterns, registered as an additional rule when any are supplied.
    /// </summary>
    public IReadOnlyList<string> CustomBlocklistPatterns { get; init; } = Array.Empty<string>();

    /// <summary>
    ///     Custom blocklist terms, added to the default weighted indicators.
    /// </summary>
    public IReadOnlyList<string> CustomBlocklistTerms { get; init; } = Array.Empty<string>();

    /// <summary>
    ///     Default options with safe defaults.
    /// </summary>
    public static SafetyEngineOptions Default { get; } = new();

    /// <summary>
    ///     Whether to stop evaluating rules as soon as one returns <see cref="Contracts.Safety.SafetyAction.Block" />.
    ///     Default is <c>true</c>.
    /// </summary>
    public bool StopOnFirstBlock { get; init; } = true;

    /// <summary>
    ///     Whether to treat rule evaluation errors as blocks.
    ///     When <c>true</c>, if a rule throws an exception, the prompt is blocked.
    ///     When <c>false</c>, the exception is logged and a warning is recorded.
    ///     Default is <c>true</c> (fail-safe).
    /// </summary>
    public bool TreatRuleErrorsAsBlocks { get; init; } = true;

    /// <summary>
    ///     Score threshold above which a warning is escalated to human review.
    ///     Warnings with severity High or Critical are escalated regardless of score.
    ///     Default is <c>10</c>.
    /// </summary>
    public int WarningEscalationScoreThreshold { get; init; } = 10;
}