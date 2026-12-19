// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         CaseFlowSchemaInitializer.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using SentinelCore.CaseFlowEngine.DBEntities;




namespace SentinelCore.CaseFlowEngine.Persistence.Schema;





/// <summary>
///     Brings the case-flow database to the shape the model expects.
/// </summary>
public interface ICaseFlowSchemaInitializer
{
    /// <summary>
    ///     Runs every embedded schema script, in order, against the case-flow database.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the schema is known to be current.</returns>
    Task EnsureSchemaAsync(CancellationToken cancellationToken = default);
}





/// <summary>
///     Applies the embedded SQL scripts that own the case-flow schema.
/// </summary>
/// <remarks>
///     Migrations are deliberately not used: the schema is defined by numbered, idempotent scripts that run
///     on startup, so an existing database is repaired in place instead of being version-stamped. The whole
///     run is a single transaction — a partially applied shape is never left behind, and a failure surfaces
///     at startup rather than on the first write.
/// </remarks>
public sealed class CaseFlowSchemaInitializer : ICaseFlowSchemaInitializer
{
    private readonly IDbContextFactory<SentinelCoreDBContext> _contextFactory;
    private readonly ILogger<CaseFlowSchemaInitializer> _logger;








    /// <summary>
    ///     Initializes a new instance of the <see cref="CaseFlowSchemaInitializer" /> class.
    /// </summary>
    /// <param name="contextFactory">The factory used to create the context the scripts run on.</param>
    /// <param name="logger">
    ///     The logger. A host that does not register logging still gets a working initializer: the
    ///     parameter is optional and falls back to <see cref="NullLogger{T}" />.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="contextFactory" /> is <see langword="null" />.</exception>
    public CaseFlowSchemaInitializer(IDbContextFactory<SentinelCoreDBContext> contextFactory, ILogger<CaseFlowSchemaInitializer>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(contextFactory);

        _contextFactory = contextFactory;
        _logger = logger ?? NullLogger<CaseFlowSchemaInitializer>.Instance;
    }








    /// <summary>
    ///     Runs every embedded, idempotent case-flow script in the catalog, in order, inside one
    ///     transaction: the commit lands only after all batches have applied, so a failure rolls the
    ///     whole run back and no partially applied shape is left behind.
    /// </summary>
    /// <param name="cancellationToken">A token that cancels the run.</param>
    /// <returns>A task that completes when the schema is known to be current.</returns>
    public async Task EnsureSchemaAsync(CancellationToken cancellationToken = default)
    {
        await using SentinelCoreDBContext context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        foreach (SchemaScript script in SchemaScriptCatalog.All)
        {
            foreach (string batch in script.Batches)
            {
                await context.Database.ExecuteSqlRawAsync(batch, cancellationToken).ConfigureAwait(false);
            }

            _logger.LogDebug("Ensured case-flow schema script {Script}.", script.Name);
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("Case-flow schema ensured with {Count} script(s).", SchemaScriptCatalog.All.Count);
    }
}
