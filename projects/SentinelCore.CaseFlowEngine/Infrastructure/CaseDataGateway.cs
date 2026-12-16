// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         CaseDataGateway.cs
// Author: Kyle L. Crowder
// Build Num:  121306



using System.Globalization;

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
public sealed class CaseDataGateway : ICaseDataGateway
{
    private readonly IDbContextFactory<SentinelCoreDBContext> _dbContextFactory;








    /// <summary>
    ///     Initializes a new instance of the <see cref="CaseDataGateway" /> class.
    /// </summary>
    /// <param name="dbContextFactory">
    ///     Factory that creates a short-lived <see cref="SentinelCoreDBContext" /> per operation.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="dbContextFactory" /> is <see langword="null" />.</exception>
    public CaseDataGateway(IDbContextFactory<SentinelCoreDBContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory ?? throw new ArgumentNullException(nameof(dbContextFactory));
    }








    /// <summary>
    ///     **Append** the operator-facing notes recorded on the specified case.
    ///     Never replaces existing notes; the new content is appended to the end of the existing notes with a timestamp.
    /// </summary>
    /// <param name="caseId">The case identifier.</param>
    /// <param name="notes">The new notes content; <see langword="null" /> is stored as empty.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>A task that completes when the notes have been written.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="caseId" /> is not positive.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the case does not exist.</exception>
    public async Task UpdateCaseNotesAsync(int caseId, string? notes, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(caseId);

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        CaseEntity? caseRecord = await GetCaseRecordAsync(db, caseId, cancellationToken).ConfigureAwait(false);

        caseRecord.Notes += $"{DateTime.Now}: {notes ?? string.Empty}\n";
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
    public async Task<int> UpsertCaseEvidenceAsync(int caseId, Evidence support, CancellationToken cancellationToken = default)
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

        EvidenceEntity? existing = support.Id > 0 ? await db.EvidenceEntities!.SingleOrDefaultAsync(e => e.Id == support.Id, cancellationToken).ConfigureAwait(false) : null;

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
    public async Task<int> UpsertCaseRemediationAsync(int caseId, Remediation support, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(caseId);
        ArgumentNullException.ThrowIfNull(support);

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        CaseEntity? caseRecord = await GetCaseRecordAsync(db, caseId, cancellationToken).ConfigureAwait(false);

        // Boundary conversion: the contract DTO is mapped to its EF entity here so no
        // persistence type ever crosses the module boundary.
        RemediationEntity entity = support.ToEntity();
        entity.CaseId = caseId;

        RemediationEntity? existing = support.Id > 0 ? await db.RemediationEntities!.SingleOrDefaultAsync(r => r.Id == support.Id, cancellationToken).ConfigureAwait(false) : null;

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
    ///     Persists the investigation report for the specified case, overwriting any report
    ///     previously stored on the case.
    /// </summary>
    /// <param name="command">The report to persist.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>A task that completes when the report has been written.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="command" /> is <see langword="null" />.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the case does not exist.</exception>
    public async Task UpsertCaseReportAsync(UploadReport command, CancellationToken cancellationToken = default)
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
    ///     Reads the case summaries matching the supplied filters, one row per case, newest first.
    ///     With neither filter supplied, every case is returned.
    /// </summary>
    /// <param name="textSearch">
    ///     Free text to find in a case's report, notes, findings, or originating signal, or
    ///     <see langword="null" /> / empty to not filter by text. Interpreted as a contains match with the
    ///     input treated literally.
    /// </param>
    /// <param name="caseNumberSearch">
    ///     The case number to filter by: the full number when complete, a numeric prefix when partial, or
    ///     <see langword="null" /> / empty to not filter by number.
    /// </param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The matching case summaries, newest first.</returns>
    public async Task<IReadOnlyList<CaseReportSummary>> SearchCaseReportsAsync(string? textSearch, string? caseNumberSearch, CancellationToken cancellationToken = default)
    {
        string? textPattern = BuildContainsPattern(textSearch);
        string? numberPrefix = string.IsNullOrWhiteSpace(caseNumberSearch) ? null : caseNumberSearch!.Trim();

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        IQueryable<CaseEntity> query = db.CaseEntities!.AsNoTracking();

        // Parsing the number filters by exact equality; non-numeric input falls back to a prefix match on
        // the identifier rendered as text, so a partial number like "192" still finds cases 19233 and up.
        if (numberPrefix is not null && int.TryParse(numberPrefix, NumberStyles.Integer, CultureInfo.InvariantCulture, out int exactCaseId) && exactCaseId > 0)
        {
            query = query.Where(c => c.Id == exactCaseId);
        }
        else if (numberPrefix is not null && numberPrefix.All(char.IsAsciiDigit))
        {
            query = query.Where(c => c.Id.ToString().StartsWith(numberPrefix));
        }

        if (textPattern is not null)
        {
            query = query.Where(c =>
                    EF.Functions.Like(c.RawReport, textPattern, LikeEscapePattern) ||
                    EF.Functions.Like(c.Notes, textPattern, LikeEscapePattern) ||
                    EF.Functions.Like(c.Findings, textPattern, LikeEscapePattern) ||
                    EF.Functions.Like(c.SignalEntity!.SignalText, textPattern, LikeEscapePattern));
        }

        List<CaseReportSummary> summaries = await query
                .OrderByDescending(c => c.Id)
                .Select(c => new CaseReportSummary(
                        c.Id,
                        c.CaseStatus,
                        c.CreatedAt,
                        c.UpdatedAt,
                        c.RawReport != null && c.RawReport.Length > 0,
                        (int?)c.RawReport!.Length ?? 0))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

        return summaries;
    }






    /// <summary>
    ///     Reads the raw report stored on the specified case, or <see langword="null" /> when there is none.
    /// </summary>
    /// <param name="caseId">The case whose report to read.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The stored report exactly as persisted, or <see langword="null" /> when the case does not exist or carries no report.</returns>
    public async Task<string?> GetCaseReportAsync(int caseId, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(caseId);

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        string? report = await db.CaseEntities!
                .AsNoTracking()
                .Where(c => c.Id == caseId)
                .Select(c => c.RawReport)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);

        return report;
    }






    /// <summary>
    ///     Loads the tracked case record for a write operation.
    /// </summary>
    /// <param name="db">The short-lived context the record is loaded into.</param>
    /// <param name="caseId">The case identifier.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The tracked case entity.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the case does not exist.</exception>
    private static async Task<CaseEntity> GetCaseRecordAsync(SentinelCoreDBContext db, int caseId, CancellationToken cancellationToken)
    {
        CaseEntity? caseRecord = await db.CaseEntities!.FirstOrDefaultAsync(c => c.Id == caseId, cancellationToken).ConfigureAwait(false);

        return caseRecord ?? throw new InvalidOperationException($"Case '{caseId}' not found.");
    }





    /// <summary>
    ///     The <see cref="EF.Functions.Like" /> escape string used for search input.
    /// </summary>
    private const string LikeEscapePattern = "\\";





    /// <summary>
    ///     Builds a LIKE pattern that matches <paramref name="text" /> anywhere in a column, with the input
    ///     treated literally.
    /// </summary>
    /// <param name="text">The text to search for, or <see langword="null" /> / empty for no text filter.</param>
    /// <returns>The escaped contains pattern, or <see langword="null" /> when there is no text filter.</returns>
    private static string? BuildContainsPattern(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        string escaped = text.Trim()
                .Replace(@"\", @"\\")
                .Replace("%", @"\%")
                .Replace("_", @"\_")
                .Replace("[", @"\[");

        return $"%{escaped}%";
    }
}
