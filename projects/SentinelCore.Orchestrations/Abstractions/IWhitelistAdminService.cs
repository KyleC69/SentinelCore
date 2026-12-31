// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         IWhitelistAdminService.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.Orchestrations.Abstractions;





/// <summary>
///     The operator-facing surface of the signal whitelist: it lists previously recorded signals that
///     may be whitelisted and adds or removes whitelist entries on the operator's behalf.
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
    /// <param name="maxResults">The maximum number of signals to return.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The recorded signals, flagged with their current whitelist state.</returns>
    Task<IReadOnlyList<Signal>> GetSignalsAsync(int maxResults = 250, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Lists the current whitelist entries, newest first.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The operator's whitelist entries.</returns>
    Task<IReadOnlyList<WhitelistEntryItem>> GetEntriesAsync(CancellationToken cancellationToken = default);








    /// <summary>
    ///     Removes a signal from the whitelist.
    /// </summary>
    /// <param name="signalWhitelistId">The <see cref="WhitelistEntryItem.Id" /> of the whitelist entry to remove.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>true</c> when an entry was removed.</returns>
    Task<bool> RemoveAsync(int signalWhitelistId, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Adds a previously recorded signal to the whitelist, embedding it on the operator's behalf.
    ///     The entry's timestamps and operator identity are filled in here, not by the caller.
    /// </summary>
    /// <param name="signalId">The <see cref="Signal.Id" /> of the recorded signal to whitelist.</param>
    /// <param name="notes">The operator-supplied reason the signal is benign.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The created whitelist entry.</returns>
    Task<WhitelistEntryItem> WhitelistSignalAsync(int signalId, string notes, CancellationToken cancellationToken = default);
}
