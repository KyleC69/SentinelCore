// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         WhitelistAdminService.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.CaseFlow;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Abstractions;




namespace SentinelCore.Orchestrations.Infrastructure;





/// <summary>
///     Composes the embedding seam with the whitelist store to give the operator a single curated list of
///     benign signals.
/// </summary>
/// <remarks>
///     Embedding happens here, once per added signal, so the persistence layer never needs an AI dependency
///     and the workflow gate never embeds on the write path.
/// </remarks>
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
    /// <param name="options">The whitelist options that name the operator identity.</param>
    /// <param name="logger">The logger for admin diagnostics.</param>
    public WhitelistAdminService(IWhitelistStore store, ISignalEmbedder embedder, IOptions<SignalWhitelistOptions> options, ILogger<WhitelistAdminService> logger)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _embedder = embedder ?? throw new ArgumentNullException(nameof(embedder));
        ArgumentNullException.ThrowIfNull(options);
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _operatorIdentity = string.IsNullOrWhiteSpace(options.Value.OperatorIdentity) ? "Operator" : options.Value.OperatorIdentity;
    }








    /// <inheritdoc />
    public Task<IReadOnlyList<WhitelistCandidate>> GetCandidatesAsync(int maxResults = 250, CancellationToken cancellationToken = default)
    {
        return _store.GetCandidatesAsync(maxResults, cancellationToken);
    }








    /// <inheritdoc />
    public Task<IReadOnlyList<SignalWhitelistEntry>> GetEntriesAsync(CancellationToken cancellationToken = default)
    {
        return _store.GetEntriesAsync(cancellationToken);
    }








    /// <inheritdoc />
    public async Task<bool> RemoveAsync(int signalWhitelistId, CancellationToken cancellationToken = default)
    {
        bool removed = await _store.RemoveAsync(signalWhitelistId, cancellationToken).ConfigureAwait(false);

        if (removed)
        {
            _logger.LogInformation("Whitelist entry {WhitelistId} removed.", signalWhitelistId);
        }

        return removed;
    }








    /// <inheritdoc />
    public async Task<SignalWhitelistEntry> WhitelistSignalAsync(WhitelistCandidate candidate, string notes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        float[]? embedding = await _embedder.TryEmbedAsync(candidate.SignalText, cancellationToken).ConfigureAwait(false);

        if (embedding is null)
        {
            _logger.LogWarning("Whitelisting signal {SignalId} without an embedding; the entry will only match exact repeats.", candidate.SignalEntityId);
        }

        SignalWhitelistEntry entry = await _store.AddAsync(candidate.SignalText, candidate.Source, embedding, _embedder.ModelId, notes, _operatorIdentity, cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("Signal {SignalId} added to the whitelist as entry {WhitelistId}.", candidate.SignalEntityId, entry.SignalWhitelistId);

        return entry;
    }
}