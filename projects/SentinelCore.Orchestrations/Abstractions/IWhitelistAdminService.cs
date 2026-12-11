// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         IWhitelistAdminService.cs
// Author: Kyle L. Crowder
// Build Num:  121010



using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.Orchestrations.Abstractions;





/// <summary>
///     The operator-facing surface of the signal whitelist: it presents previously recorded signals as
///     candidates and adds or removes whitelist entries on the operator's behalf.
/// </summary>
/// <remarks>
///     This seam exists so the UI never has to know that an embedding model is involved. Adding an entry
///     embeds the signal once, here, and persists the vector with the entry.
/// </remarks>
public interface IWhitelistAdminService
{



    /// <summary>
    ///     Lists previously recorded signals the operator may whitelist.
    /// </summary>
    /// <param name="maxResults">The maximum number of candidates to return.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The candidate signals, flagged with their current whitelist state.</returns>
    Task<IReadOnlyList<WhitelistCandidate>> GetCandidatesAsync(int maxResults = 250, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Lists the current whitelist entries, newest first.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The operator's whitelist entries.</returns>
    Task<IReadOnlyList<SignalWhitelistEntry>> GetEntriesAsync(CancellationToken cancellationToken = default);








    /// <summary>
    ///     Removes a signal from the whitelist.
    /// </summary>
    /// <param name="signalWhitelistId">The <see cref="SignalWhitelistEntry.SignalWhitelistId" /> to remove.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>true</c> when an entry was removed.</returns>
    Task<bool> RemoveAsync(int signalWhitelistId, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Adds a previously recorded signal to the whitelist, embedding it on the operator's behalf.
    /// </summary>
    /// <param name="candidate">The candidate signal to whitelist.</param>
    /// <param name="notes">The operator-supplied reason the signal is benign.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The created whitelist entry.</returns>
    Task<SignalWhitelistEntry> WhitelistSignalAsync(WhitelistCandidate candidate, string notes, CancellationToken cancellationToken = default);
}