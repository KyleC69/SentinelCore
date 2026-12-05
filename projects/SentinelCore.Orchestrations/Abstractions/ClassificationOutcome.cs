// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ClassificationOutcome.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.Contracts.Contracts;




namespace SentinelCore.Orchestrations.Abstractions;





/// <summary>
///     The result of one classification attempt.
/// </summary>
/// <remarks>
///     The shape is deliberately incapable of carrying a <see cref="Microsoft.Extensions.AI.ChatMessage" />:
///     a classification either produced a validated objective or it did not. Operator-facing text is the
///     executor's concern, so prose can never be mistaken for an objective downstream.
/// </remarks>
public abstract record ClassificationOutcome
{



    private ClassificationOutcome()
    {
    }





    /// <summary>
    ///     The classifier produced a validated objective.
    /// </summary>
    /// <param name="Objective">The objective. Never <see langword="null" />.</param>
    public sealed record Succeeded(InvestigationObjective Objective) : ClassificationOutcome;





    /// <summary>
    ///     The classifier produced no usable objective.
    /// </summary>
    /// <param name="Reason">An operator-readable reason. Never empty.</param>
    public sealed record Rejected(string Reason) : ClassificationOutcome;




}
