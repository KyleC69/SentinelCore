// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         SafetyRuleResult.cs
// Author: Kyle L. Crowder
// Build Num:  121706



namespace SentinelCore.Contracts.Safety;





/// <summary>
///     The result of evaluating a single safety rule against a prompt.
/// </summary>
public sealed class SafetyRuleResult
{
    public SafetyRuleResult(string ruleName, SafetyAction action, SafetySeverity severity, string reason, int score = 0, IReadOnlyList<SafetyIndicator>? matchedIndicators = null)
    {
        RuleName = ruleName;
        Action = action;
        Severity = severity;
        Reason = reason;
        Score = score;
        MatchedIndicators = matchedIndicators ?? Array.Empty<SafetyIndicator>();
    }








    /// <summary>The recommended action.</summary>
    public SafetyAction Action { get; init; }

    /// <summary>Whether this result represents a violation (Block or Warn).</summary>
    public bool IsViolation
    {
        get => Action is SafetyAction.Block or SafetyAction.Warn;
    }

    /// <summary>The indicators that matched and contributed to the score.</summary>
    public IReadOnlyList<SafetyIndicator> MatchedIndicators { get; init; }

    /// <summary>A human-readable explanation of why the rule triggered (or not).</summary>
    public string Reason { get; init; }

    /// <summary>The name of the rule that produced this result.</summary>
    public string RuleName { get; init; }

    /// <summary>Weighted score accumulated by the rule for this prompt.</summary>
    public int Score { get; init; }

    /// <summary>The severity of the violation, if any.</summary>
    public SafetySeverity Severity { get; init; }








    /// <summary>Creates an allow result.</summary>
    public static SafetyRuleResult Allow(string ruleName, string reason = "No violation detected.", int score = 0, IReadOnlyList<SafetyIndicator>? matchedIndicators = null)
    {
        return new(ruleName, SafetyAction.Allow, SafetySeverity.None, reason, score, matchedIndicators);
    }








    /// <summary>Creates a block result.</summary>
    public static SafetyRuleResult Block(string ruleName, SafetySeverity severity, string reason, int score = 0, IReadOnlyList<SafetyIndicator>? matchedIndicators = null)
    {
        return new(ruleName, SafetyAction.Block, severity, reason, score, matchedIndicators);
    }








    /// <summary>Creates a warn result.</summary>
    public static SafetyRuleResult Warn(string ruleName, SafetySeverity severity, string reason, int score = 0, IReadOnlyList<SafetyIndicator>? matchedIndicators = null)
    {
        return new(ruleName, SafetyAction.Warn, severity, reason, score, matchedIndicators);
    }
}