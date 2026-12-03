// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ISignalEmbedder.cs
// Author: Kyle L. Crowder
// Build Num:  120221



namespace SentinelCore.Orchestrations.Abstractions;





/// <summary>
///     Produces the vector representation of a signal's text so signals can be compared by meaning rather than
///     by exact wording.
/// </summary>
/// <remarks>
///     <para>
///         The embedder is a fail-open seam: it returns <c>null</c> instead of throwing when no vector can be
///         produced. A whitelist that cannot embed must never suppress an investigation.
///     </para>
///     <para>
///         The embedder never alters the signal text it is given; it only derives a vector from it.
///     </para>
/// </remarks>
public interface ISignalEmbedder
{



    /// <summary>
    ///     Gets the identifier of the embedding model this instance produces vectors with.
    /// </summary>
    string ModelId { get; }








    /// <summary>
    ///     Attempts to produce the embedding of a signal's text.
    /// </summary>
    /// <param name="signalText">The signal text exactly as received from its source.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The embedding vector, or <c>null</c> when no vector could be produced.</returns>
    Task<float[]?> TryEmbedAsync(string signalText, CancellationToken cancellationToken = default);
}