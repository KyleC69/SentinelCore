// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         SafetySeverity.cs
// Author: Kyle L. Crowder
// Build Num:  121706



namespace SentinelCore.Contracts.Safety;





/// <summary>
///     Represents the severity level of a safety rule violation.
/// </summary>
public enum SafetySeverity
{
    /// <summary>No violation — the prompt passed the rule.</summary>
    None = 0,

    /// <summary>A low-severity violation — informational, does not block.</summary>
    Low = 1,

    /// <summary>A medium-severity violation — warning, may be logged but does not block.</summary>
    Medium = 2,

    /// <summary>A high-severity violation — the prompt is blocked.</summary>
    High = 3,

    /// <summary>A critical violation — the prompt is blocked and may trigger alerts.</summary>
    Critical = 4
}