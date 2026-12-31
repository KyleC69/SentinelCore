// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         WhitelistStore.cs
// Author: Kyle L. Crowder
// Build Num:  122918



using Microsoft.EntityFrameworkCore;

using SentinelCore.CaseFlowEngine.DBEntities;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.CaseFlowEngine.Persistence;





/// <summary>
///     Entity Framework Core implementation of <see cref="IWhitelistStore" />.
/// </summary>
/// <remarks>
///     Persistence follows the convention the other stores in this folder already use
///     (<see cref="PatternMemoryStore" />, <see cref="EvidenceStore" />, <see cref="SignalRepository" />): one
///     short-lived context per operation taken from the injected factory, never a stored context. Matching tries
///     the exact text fingerprint first and only then compares embeddings, so a verbatim repeat is cheap and
///     always wins over a fuzzy near-miss.
/// </remarks>
public sealed class WhitelistStore : IWhitelistStore
{
    private readonly IDbContextFactory<SentinelCoreDBContext> _dbContextFactory;








    /// <summary>
    ///     Initializes a new instance of the <see cref="WhitelistStore" /> class.
    /// </summary>
    /// <param name="dbContextFactory">
    ///     Factory that creates a short-lived <see cref="SentinelCoreDBContext" /> per operation.
    /// </param>
    public WhitelistStore(IDbContextFactory<SentinelCoreDBContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory ?? throw new ArgumentNullException(nameof(dbContextFactory));
    }








    /// <summary>
    ///     Deactivates a whitelist entry by setting its <see cref="SignalWhitelistEntity.IsActive" /> property to <c>false</c>
    ///     .
    /// </summary>
    /// <param name="signalWhitelistId">
    ///     The unique identifier of the whitelist entry to deactivate.
    /// </param>
    /// <param name="cancellationToken">
    ///     A <see cref="CancellationToken" /> that can be used to cancel the asynchronous operation.
    /// </param>
    /// <returns>
    ///     A <see cref="Task{TResult}" /> representing the asynchronous operation, containing <c>true</c> if the entry was
    ///     successfully deactivated;
    ///     otherwise, <c>false</c> if the entry was not found.
    /// </returns>
    /// <remarks>
    ///     This method uses a short-lived database context to perform the operation.
    /// </remarks>
    public async Task<bool> DeactivateWhitelistEntryAsync(int signalWhitelistId, CancellationToken cancellationToken = default)
    {
        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        SignalWhitelistEntity? entity = await db.SignalWhitelists!.FirstOrDefaultAsync(e => e.Id == signalWhitelistId, cancellationToken).ConfigureAwait(false);
        if (entity is null)
        {
            return false;
        }

        entity.IsActive = false;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return true;
    }








    /// <summary>
    ///     Lists every whitelist entry, newest first.
    /// </summary>
    public async Task<IReadOnlyList<WhitelistEntryItem>> GetEntriesAsync(CancellationToken cancellationToken = default)
    {
        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        //TODO: Implement this method to retrieve all whitelist entries from the database and return them in a DTO.;

        return default;
    }







    /// <summary>
    /// Determines whether the supplied signal text matches a signal entry already in the database and if so, it checks for whitelist status and
    /// returns a <see cref="WhitelistMatch"/> describing the match. If the signal exists and is not whitelisted a 0 will be returned for the WhitelistId.
    /// </summary>
    /// <param name="signalText">The raw signal text to compare against Signals whitelisted entries.</param>
    /// <param name="ct">A cancellation token that can be used to cancel the asynchronous operation.</param>
    /// <returns>A task representing the asynchronous operation. Its result is a <see cref="WhitelistMatch"/> describing the
    /// matched whitelist entry, or <c>null</c> when no active entry matches.</returns>
    /// <exception cref="NotImplementedException">Thrown because the operation is not yet implemented.</exception>
    public async Task<WhitelistMatch> FindMatchAsync(string signalText, CancellationToken ct)
    {
        //TODO: Must get the vector embedding for the signalText and compare it to the signal embeddings of all signal entries in the database. If a match is found,
        //it then checks if the signal is in the whitelist table and is active. Returns a WhitelistMatch object with the details of the match. If no signal is found null is returned,
        // If the signal is found but is not in the whitelist table or is inactive, a WhitelistMatch object is returned with the WhitelistId set to 0.
        throw new NotImplementedException();
    }








}
