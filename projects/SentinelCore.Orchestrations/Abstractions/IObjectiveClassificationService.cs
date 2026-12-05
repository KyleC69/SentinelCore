// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         IObjectiveClassificationService.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using Microsoft.Extensions.AI;




namespace SentinelCore.Orchestrations.Abstractions;





/// <summary>
///     Classifies one signal into an <see cref="Contracts.Contracts.InvestigationObjective" />.
/// </summary>
/// <remarks>
///     <para>
///         A deep module: the interface is one method and one discriminated result, while the
///         implementation owns prompt assembly, the schema-bound agent call, the per-call budget,
///         required-field validation, and the single corrective retry.
///     </para>
///     <para>
///         It never returns a <see cref="ChatMessage" />, so text can never be mistaken for an objective,
///         and it never throws for a model or parse failure — a bad response is a
///         <see cref="ClassificationOutcome.Rejected" />.
///     </para>
/// </remarks>
public interface IObjectiveClassificationService
{

    /// <summary>
    ///     Classifies <paramref name="signal" />.
    /// </summary>
    /// <param name="signal">The signal to classify.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>
    ///     <see cref="ClassificationOutcome.Succeeded" /> with a validated objective, or
    ///     <see cref="ClassificationOutcome.Rejected" /> with an operator-readable reason.
    /// </returns>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken" /> is cancelled.</exception>
    ValueTask<ClassificationOutcome> ClassifyAsync(ChatMessage signal, CancellationToken cancellationToken = default);




}
