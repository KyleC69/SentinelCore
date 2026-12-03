// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         IWhitelistStore.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.Contracts.Abstractions;





/// <summary>
///     Stores and queries the operator's <see cref="Signal" /> whitelist and records every suppression.
/// </summary>
/// <remarks>
///     <para>
///         The store is deliberately free of any AI dependency: callers supply the embedding vector, exactly as
///         <see cref="IPatternMemoryStore" /> does. Embedding generation is the caller's seam.
///     </para>
///     <para>
///         Matching is scoped globally — an entry silences its signal regardless of which subsystem reported it.
///     </para>
/// </remarks>
public interface IWhitelistStore
{



    /// <summary>
    ///     Adds a signal to the whitelist.
    /// </summary>
    /// <param name="signalText">The signal text exactly as received from its source.</param>
    /// <param name="source">The registered origin of the signal.</param>
    /// <param name="embedding">The embedding of <paramref name="signalText" />, or <c>null</c> when unavailable.</param>
    /// <param name="embeddingModelId">The identifier of the model that produced <paramref name="embedding" />.</param>
    /// <param name="notes">The operator-supplied reason the signal is benign.</param>
    /// <param name="addedBy">The identity of the operator adding the entry.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The newly created whitelist entry.</returns>
    Task<SignalWhitelistEntry> AddAsync(string signalText, string source, float[]? embedding, string embeddingModelId, string notes, string addedBy, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Determines whether the supplied signal is on the whitelist.
    /// </summary>
    /// <param name="signalText">The signal text exactly as received from its source.</param>
    /// <param name="embedding">The embedding of <paramref name="signalText" />, or <c>null</c> when unavailable.</param>
    /// <param name="embeddingModelId">The identifier of the model that produced <paramref name="embedding" />.</param>
    /// <param name="similarityThreshold">
    ///     The minimum cosine similarity, between zero and one, for an embedding match.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The matched whitelist entry, or <c>null</c> when the signal is not whitelisted.</returns>
    Task<WhitelistMatch?> FindMatchAsync(string signalText, float[]? embedding, string embeddingModelId, double similarityThreshold, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Lists previously recorded signals that the operator may add to the whitelist, newest first.
    /// </summary>
    /// <param name="maxResults">The maximum number of candidates to return.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The candidate signals, flagged with their current whitelist state.</returns>
    Task<IReadOnlyList<WhitelistCandidate>> GetCandidatesAsync(int maxResults = 250, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Lists every whitelist entry, newest first.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The operator's whitelist entries.</returns>
    Task<IReadOnlyList<SignalWhitelistEntry>> GetEntriesAsync(CancellationToken cancellationToken = default);








    /// <summary>
    ///     Records a suppression: the audit trail an operator sees for a signal that was logged but not investigated.
    /// </summary>
    /// <param name="match">The whitelist match that suppressed the signal.</param>
    /// <param name="signalText">The signal text exactly as received from its source.</param>
    /// <param name="source">The registered origin of the signal.</param>
    /// <param name="embeddingModelId">The identifier of the model used for the comparison.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The persisted hit record.</returns>
    Task<SignalWhitelistHit> RecordHitAsync(WhitelistMatch match, string signalText, string source, string embeddingModelId, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Removes a signal from the whitelist and clears the whitelisted flag on any matching signal record.
    /// </summary>
    /// <param name="signalWhitelistId">The <see cref="SignalWhitelistEntry.SignalWhitelistId" /> to remove.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>true</c> when an entry was removed.</returns>
    Task<bool> RemoveAsync(int signalWhitelistId, CancellationToken cancellationToken = default);
}