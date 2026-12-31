// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         WhitelistAdminService.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using System.Security.Principal;

using Microsoft.Extensions.Logging;

using SentinelCore.CaseFlowEngine.Persistence;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.CaseFlow;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Abstractions;




namespace SentinelCore.Orchestrations.Infrastructure;




public sealed class WhitelistAdminService : IWhitelistAdminService
{
    private readonly ISignalEmbedder _embedder;
    private readonly ILogger<WhitelistAdminService> _logger;
    private readonly string _operatorIdentity;
    private readonly IWhitelistStore _store;








    /// <summary>
    ///     Initializes a new instance of the <see cref="WhitelistAdminService" /> class.
    /// </summary>
    /// <param name="store">The whitelist persistence store.</param>
    /// <param name="embedder">The signal embedder used when an entry is added.</param>
    /// <param name="logger">The logger for admin diagnostics.</param>
    public WhitelistAdminService(IWhitelistStore store, ISignalEmbedder embedder, ILogger<WhitelistAdminService> logger)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _embedder = embedder ?? throw new ArgumentNullException(nameof(embedder));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _operatorIdentity = GetOperatorName();

    }








    /// <summary>
    ///     Lists previously recorded signals the operator may whitelist.
    /// </summary>
    /// <param name="maxResults">The maximum number of signals to return.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The recorded signals, flagged with their current whitelist state.</returns>
    public Task<IReadOnlyList<Signal>> GetSignalsAsync(int maxResults = 250, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }








    private static string GetOperatorName()
    {
        return WindowsIdentity.GetCurrent().Name;
    }






    /// <summary>Lists the operator's current whitelist entries, newest first; a delegation to the store.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The operator's whitelist entries.</returns>
    public Task<IReadOnlyList<WhitelistEntryItem>> GetEntriesAsync(CancellationToken cancellationToken = default)
    {
        return _store.GetEntriesAsync(cancellationToken);
    }








    /// <summary>
    ///     Removes a signal from the whitelist.
    /// </summary>
    /// <param name="signalWhitelistId">The <see cref="WhitelistEntryItem.Id" /> of the whitelist entry to remove.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>true</c> when an entry was removed.</returns>
    public Task<bool> RemoveAsync(int signalWhitelistId, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }








    /// <summary>
    ///     Adds a previously recorded signal to the whitelist, embedding it on the operator's behalf.
    ///     The entry's timestamps and operator identity are filled in here, not by the caller.
    /// </summary>
    /// <param name="signalId">The <see cref="Signal.Id" /> of the recorded signal to whitelist.</param>
    /// <param name="notes">The operator-supplied reason the signal is benign.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The created whitelist entry.</returns>
    public Task<WhitelistEntryItem> WhitelistSignalAsync(int signalId, string notes, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }



}
