// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         SafetyAction.cs
// Author: Kyle L. Crowder
// Build Num:  121706



namespace SentinelCore.Contracts.Safety;





/// <summary>
///     Represents the action a safety rule recommends for a given prompt.
/// </summary>
public enum SafetyAction
{
    /// <summary>The prompt is allowed to proceed to the AI model.</summary>
    Allow = 0,

    /// <summary>The prompt is blocked and will not reach the AI model.</summary>
    Block = 1,

    /// <summary>The prompt is allowed but flagged for monitoring.</summary>
    Warn = 2
}