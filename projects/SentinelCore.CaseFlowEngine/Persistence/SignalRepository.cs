// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         SignalRepository.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using Microsoft.Data.SqlTypes;

using Microsoft.EntityFrameworkCore;

using SentinelCore.CaseFlowEngine.DBEntities;
using SentinelCore.Contracts;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.CaseFlowEngine.Persistence;





/// <summary>
///     Entity Framework Core implementation of <see cref="ISignalRepository" />.
/// </summary>
public sealed class SignalRepository : ISignalRepository
{
    private readonly IDbContextFactory<SentinelCoreDBContext> _dbContextFactory;








    /// <summary>
    ///     Initializes a new instance of the <see cref="SignalRepository" /> class.
    /// </summary>
    /// <param name="dbContextFactory">
    ///     Factory that creates a short-lived <see cref="SentinelCoreDBContext" /> per operation.
    /// </param>
    public SignalRepository(IDbContextFactory<SentinelCoreDBContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory ?? throw new ArgumentNullException(nameof(dbContextFactory));
    }








    /// <summary>
    ///     Persists a signal and returns its generated record identifier.
    /// </summary>
    public async Task<int> AddAsync(Signal signal, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(signal);

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        SignalEntity entity = signal.ToEntity();

        db.SignalEntities!.Add(entity);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return entity.Id;
    }





    /// <summary>
    ///     Lists persisted signals that have no vector in their Embedding column, oldest recorded first.
    /// </summary>
    /// <remarks>
    ///     Signals whose text is whitespace only are excluded: the embedder can never produce a vector for
    ///     them, so they are not missing work but permanently unembeddable and must not queue forever.
    ///     The check strips the whitespace characters SQL can compare before the query so a row padded with
    ///     tabs or line breaks is excluded as fully as a row padded with spaces.
    /// </remarks>
    public async Task<IReadOnlyList<Signal>> ListSignalsMissingEmbeddingAsync(int maxResults = 250, CancellationToken cancellationToken = default)
    {
        if (maxResults <= 0)
        {
            return [];
        }

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        List<SignalEntity> entities = await db.SignalEntities!.AsNoTracking()
                .Where(s => s.Embedding == null && s.SignalText != null && s.SignalText.Replace(" ", string.Empty).Replace("\t", string.Empty).Replace("\r", string.Empty).Replace("\n", string.Empty) != string.Empty)
                .OrderBy(s => s.FirstSeen)
                .ThenBy(s => s.Id)
                .Take(maxResults)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

        return entities.Select(entity => entity.ToContract()).ToList();
    }





    /// <summary>
    ///     Persists the vector representation of a signal's text to the signal record.
    /// </summary>
    /// <remarks>
    ///     The predicate keeps the write idempotent and race safe: a record that gained a vector while the
    ///     caller was embedding is left alone rather than overwritten with a second vector.
    /// </remarks>
    public async Task<bool> SaveSignalEmbeddingAsync(int signalEntityId, float[] embedding, CancellationToken cancellationToken = default)
    {
        if (embedding is not { Length: > 0 })
        {
            return false;
        }

        if (embedding.Length != EmbeddingDimensions.VectorDimension)
        {
            // Nothing is stored outside the platform dimension; the column and the comparable space require it.
            return false;
        }

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        SignalEntity? entity = await db.SignalEntities!.FirstOrDefaultAsync(s => s.Id == signalEntityId && s.Embedding == null, cancellationToken).ConfigureAwait(false);
        if (entity is null)
        {
            return false;
        }

        entity.Embedding = new SqlVector<float>(embedding);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }
}
