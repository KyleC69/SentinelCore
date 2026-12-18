// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         SafetyIndicator.cs
// Author: Kyle L. Crowder
// Build Num:  121706



namespace SentinelCore.Contracts.Safety;





/// <summary>
///     Represents a term or phrase that may trigger a safety assessment of a prompt before the prompt
///     sees the context or any other agent.
/// </summary>
/// <param name="Term">The word or phrase.</param>
/// <param name="Category">A descriptive name for the group of terms.</param>
/// <param name="Weight">
///     An accumulative weight for all identified terms in the prompt. When the accumulated weight
///     exceeds a threshold, the prompt is flagged for review or blocked.
/// </param>
/// <param name="RequiresImmediateReview">
///     Determines whether the term immediately triggers review or whether additional terms are required.
/// </param>
public sealed record SafetyIndicator(string Term, string Category, int Weight, bool RequiresImmediateReview);