// Solution: SentinelCore
// Project:   SentinelCore.Safety
// File:         ISafetyRuleEngine.cs
// Author: Kyle L. Crowder
// Build Num:  121706



namespace SentinelCore.Safety;





/// <summary>
///     Evaluates a prompt against a configured set of safety rules and returns an aggregate verdict.
/// </summary>
public interface ISafetyRuleEngine
{
    /// <summary>
    ///     Evaluates all rules against the given context and returns the aggregate result.
    /// </summary>
    /// <param name="context">The evaluation context containing the messages to inspect.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The aggregate evaluation result.</returns>
    Task<SafetyEvaluationResult> EvaluateAsync(SafetyEvaluationContext context, CancellationToken cancellationToken = default);
}