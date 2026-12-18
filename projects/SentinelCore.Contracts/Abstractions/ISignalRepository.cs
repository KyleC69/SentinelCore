// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         ISignalRepository.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.Contracts.Abstractions;





/// <summary>
///     Stores and retrieves signal records.
/// </summary>
public interface ISignalRepository
{
    /// <summary>
    ///     Persists a signal and returns its auto-generated database Id.
    /// </summary>
    /// <param name="signal">The signal to persist.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The auto-generated database Id of the persisted signal.</returns>
    Task<int> AddAsync(Signal signal, CancellationToken cancellationToken = default);





    /// <summary>
    ///     Lists persisted signals whose Embedding column holds no vector yet, oldest recorded first.
    /// </summary>
    /// <param name="maxResults">The maximum number of signals to return.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The signals that do not have an embedding, each carrying its verbatim SignalText.</returns>
    Task<IReadOnlyList<Signal>> ListSignalsMissingEmbeddingAsync(int maxResults = 250, CancellationToken cancellationToken = default);





    /// <summary>
    ///     Persists the vector representation of a signal's text to the signal record.
    /// </summary>
    /// <param name="signalEntityId">The <see cref="Signal.Id" /> database record identifier of the signal.</param>
    /// <param name="embedding">The vector produced for the signal's text. An empty vector is not persisted.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>true</c> when the vector was persisted; <c>false</c> when no such record exists, the vector is empty, or the record already carries an embedding.</returns>
    Task<bool> SaveSignalEmbeddingAsync(int signalEntityId, float[] embedding, CancellationToken cancellationToken = default);
}
