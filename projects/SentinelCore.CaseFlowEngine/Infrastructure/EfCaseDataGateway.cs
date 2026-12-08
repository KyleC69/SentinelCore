using Microsoft.EntityFrameworkCore;

using SentinelCore.CaseFlowEngine.Contracts;
using SentinelCore.CaseFlowEngine.DBEntities;
using SentinelCore.CaseFlowEngine.Persistence;
using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.CaseFlowEngine.Infrastructure;

/// <summary>
///     Entity Framework Core implementation of <see cref="ICaseDataGateway" />.
/// </summary>
/// <remarks>
///     Follows the CFE persistence convention: one short-lived <see cref="SentinelCoreDBContext" />
///     per operation taken from the injected factory, never a stored context.
/// </remarks>
public sealed class EfCaseDataGateway : ICaseDataGateway
{
    private readonly IDbContextFactory<SentinelCoreDBContext> _dbContextFactory;








    /// <summary>
    ///     Initializes a new instance of the <see cref="EfCaseDataGateway" /> class.
    /// </summary>
    /// <param name="dbContextFactory">
    ///     Factory that creates a short-lived <see cref="SentinelCoreDBContext" /> per operation.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="dbContextFactory" /> is <see langword="null" />.</exception>
    public EfCaseDataGateway(IDbContextFactory<SentinelCoreDBContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory ?? throw new ArgumentNullException(nameof(dbContextFactory));
    }








    /// <summary>
    ///     Gets the current input snapshot for the specified case.
    /// </summary>
    /// <param name="caseId">The case identifier.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The case input, or <see langword="null" /> when the case does not exist.</returns>
    public async Task<CaseInput?> GetInputAsync(
            int caseId,
            CancellationToken cancellationToken = default)
    {
        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        return await db.CaseEntities
                .AsNoTracking()
                .Where(c => c.Id == caseId)
                .Select(c => new CaseInput(c.Id, c.CaseStatus, c.Notes))
                .SingleOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
    }










    /// <summary>
    ///     Persists the investigation report for the specified case, overwriting any report
    ///     previously stored on the case.
    /// </summary>
    /// <param name="command">The report to persist.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>A task that completes when the report has been written.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="command" /> is <see langword="null" />.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the case does not exist.</exception>
    public async Task UpsertCaseReportAsync(
            UploadReport command,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(command.CaseId);

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        CaseEntity? caseRecord = await GetCaseRecordAsync(db, command.CaseId, cancellationToken).ConfigureAwait(false);

        caseRecord.RawReport = command.Report;
        caseRecord.UpdatedAt = DateTime.Now;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }





    /// <summary>
    ///     Attaches the evidence item to the case, or updates the evidence record already on the
    ///     case when the item carries the record identifier of that existing evidence.
    /// </summary>
    /// <remarks>
    ///     The DTO is converted at the persistence boundary through the attached
    ///     <c>ToEntity</c> mapping extension; the gateway then scopes the record to the case
    ///     supplied as the parameter. Creation timestamps of an existing record are preserved.
    /// </remarks>
    /// <param name="caseId">The case the supporting object belongs to.</param>
    /// <param name="support">The evidence contract object to attach or update.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The record identifier of the attached or updated evidence.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="caseId" /> is not positive.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="support" /> is <see langword="null" />.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the case does not exist or when the referenced evidence belongs to another case.
    /// </exception>
    public async Task<int> UpsertCaseEvidenceAsync(
            int caseId,
            Evidence support,
            CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(caseId);
        ArgumentNullException.ThrowIfNull(support);

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        CaseEntity? caseRecord = await GetCaseRecordAsync(db, caseId, cancellationToken).ConfigureAwait(false);

        // Boundary conversion: the contract DTO is mapped to its EF entity here so no
        // persistence type ever crosses the module boundary.
        EvidenceEntity entity = support.ToEntity();
        entity.CaseId = caseId;
        // The parent navigation is never adopted from the DTO: the case is scoped by the
        // parameter, and a mapped navigation would graft a phantom case into the change graph.
        entity.CaseEntity = null!;

        EvidenceEntity? existing = support.Id > 0
                ? await db.EvidenceEntities!.SingleOrDefaultAsync(e => e.Id == support.Id, cancellationToken).ConfigureAwait(false)
                : null;

        if (existing is not null)
        {
            if (existing.CaseId != caseId)
            {
                throw new InvalidOperationException($"Evidence '{support.Id}' is not attached to case '{caseId}'.");
            }

            existing.CollectorAgent = entity.CollectorAgent;
            existing.SourcePath = entity.SourcePath;
            existing.SourceType = entity.SourceType;
            existing.Observation = entity.Observation;
            existing.ObservedAt = entity.ObservedAt;
            existing.Confidence = entity.Confidence;
            // CreatedAt keeps its original audit stamp; the record identifier is never reassigned.
        }
        else
        {
            db.EvidenceEntities!.Add(entity);
        }

        caseRecord.UpdatedAt = DateTime.Now;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return existing is not null ? existing.Id : entity.Id;
    }





    /// <summary>
    ///     Attaches the remediation item to the case, or updates the remediation record already on
    ///     the case when the item carries the record identifier of that existing remediation.
    /// </summary>
    /// <remarks>
    ///     The DTO is converted at the persistence boundary through the attached
    ///     <c>ToEntity</c> mapping extension; the gateway then scopes the record to the case
    ///     supplied as the parameter. A new attach lets the database allocate the record
    ///     identifier; the verification stamp of an existing record is left untouched.
    /// </remarks>
    /// <param name="caseId">The case the supporting object belongs to.</param>
    /// <param name="support">The remediation contract object to attach or update.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The record identifier of the attached or updated remediation.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="caseId" /> is not positive.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="support" /> is <see langword="null" />.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the case does not exist or when the referenced remediation belongs to another case.
    /// </exception>
    public async Task<int> UpsertCaseRemediationAsync(
            int caseId,
            Remediation support,
            CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(caseId);
        ArgumentNullException.ThrowIfNull(support);

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        CaseEntity? caseRecord = await GetCaseRecordAsync(db, caseId, cancellationToken).ConfigureAwait(false);

        // Boundary conversion: the contract DTO is mapped to its EF entity here so no
        // persistence type ever crosses the module boundary.
        RemediationEntity entity = support.ToEntity();
        entity.CaseId = caseId;

        RemediationEntity? existing = support.Id > 0
                ? await db.RemediationEntities!.SingleOrDefaultAsync(r => r.Id == support.Id, cancellationToken).ConfigureAwait(false)
                : null;

        if (existing is not null)
        {
            if (existing.CaseId != caseId)
            {
                throw new InvalidOperationException($"Remediation '{support.Id}' is not attached to case '{caseId}'.");
            }

            existing.Summary = entity.Summary;
            existing.Command = entity.Command;
            existing.Confidence = entity.Confidence;
            existing.Impact = entity.Impact;
            existing.Notes = entity.Notes;
            // AgentVerified is owned by the verification workflow and is deliberately untouched.
        }
        else
        {
            // The record identifier is database-generated: a fresh attach always allocates one.
            entity.Id = 0;
            db.RemediationEntities!.Add(entity);
        }

        caseRecord.UpdatedAt = DateTime.Now;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return existing is not null ? existing.Id : entity.Id;
    }





    /// <summary>
    ///     Replaces the operator-facing notes recorded on the specified case.
    /// </summary>
    /// <param name="caseId">The case identifier.</param>
    /// <param name="notes">The new notes content; <see langword="null" /> is stored as empty.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>A task that completes when the notes have been written.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="caseId" /> is not positive.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the case does not exist.</exception>
    public async Task UpdateCaseNotesAsync(
            int caseId,
            string? notes,
            CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(caseId);

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        CaseEntity? caseRecord = await GetCaseRecordAsync(db, caseId, cancellationToken).ConfigureAwait(false);

        caseRecord.Notes = notes ?? string.Empty;
        caseRecord.UpdatedAt = DateTime.Now;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }





    /// <summary>
    ///     Loads the tracked case record for a write operation.
    /// </summary>
    /// <param name="db">The short-lived context the record is loaded into.</param>
    /// <param name="caseId">The case identifier.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The tracked case entity.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the case does not exist.</exception>
    private static async Task<CaseEntity> GetCaseRecordAsync(
            SentinelCoreDBContext db,
            int caseId,
            CancellationToken cancellationToken)
    {
        CaseEntity? caseRecord = await db.CaseEntities!
                .FirstOrDefaultAsync(c => c.Id == caseId, cancellationToken)
                .ConfigureAwait(false);

        return caseRecord ?? throw new InvalidOperationException($"Case '{caseId}' not found.");
    }
}

