// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         IEmbeddingCardHealth.cs
// Author: Kyle L. Crowder
// Build Num:  121707



namespace SentinelCore.Orchestrations.Abstractions;





/// <summary>
///     Publishes the health of the platform's single embedding card, as the provider pipeline sees it.
/// </summary>
/// <remarks>
///     <para>
///         The card is validated empirically: the first generation through the card is its validation, and
///         every vector is measured against the platform dimension before anything is stored. A card that
///         misses the dimension, returns an empty vector, or cannot be built marks itself unhealthy here;
///         the embedding health is what the model gate reads to raise system degradation. A repaired card
///         returns the gate to healthy on the next evaluation, without a restart.
///     </para>
///     <para>
///         Health is loud but open: a degraded card is reported at full volume while the control flow stays
///         open — a null embedding never blocks an investigation.
///     </para>
/// </remarks>
public interface IEmbeddingCardHealth
{
    /// <summary>
    ///     Gets the name of the embedding model whose vectors the platform currently accepts, or an empty
    ///     string when the health is unknown because no vector has yet passed the card.
    /// </summary>
    string ModelId { get; }

    /// <summary>
    ///     Gets a value indicating whether the embedding card can produce usable vectors.
    /// </summary>
    /// <remarks>
    ///     Health is unknown rather than healthy until the first vector passes, so a never-exercised card is
    ///     not reported as a capability by mistake.
    /// </remarks>
    bool IsKnownHealthy { get; }

    /// <summary>
    ///     Gets the problem that currently blocks the card, or <c>null</c> when no problem is known.
    /// </summary>
    string? Problem { get; }

    /// <summary>
    ///     Gets the UTC timestamp of the most recent health change.
    /// </summary>
    DateTime? CheckedAtUtc { get; }





    /// <summary>
    ///     Raised whenever the health of the embedding card changes.
    /// </summary>
    event EventHandler? Changed;





    /// <summary>
    ///     Records that a vector the platform accepts has passed the card.
    /// </summary>
    /// <param name="modelId">The identifier of the embedding model that produced the vector.</param>
    void ReportHealthy(string modelId);





    /// <summary>
    ///     Records why the card cannot currently serve vectors.
    /// </summary>
    /// <param name="problem">The operator-readable problem. Repeat reports of the same problem are silent.</param>
    void ReportProblem(string problem);
}
