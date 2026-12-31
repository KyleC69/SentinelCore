// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         CaseFile.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using System.Globalization;

using Microsoft.EntityFrameworkCore;

using SentinelCore.CaseFlowEngine.Contracts;
using SentinelCore.CaseFlowEngine.DBEntities;
using SentinelCore.CaseFlowEngine.DBEntities.Data.Entities;
using SentinelCore.CaseFlowEngine.Persistence;
using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.CaseFlowEngine.Infrastructure;





/// <summary>
///     Entity Framework Core implementation of <see cref="ICaseFile" />.
/// </summary>
/// <remarks>
///     <para>
///         Follows the Case Flow Engine's persistence convention: one short-lived
///         <see cref="SentinelCoreDBContext" /> per operation taken from the injected factory, never a stored
///         context.
///     </para>
///     <para>
///         Every write opens the case row through <see cref="CaseRow" />, so "the case must exist" and the
///         <see cref="CaseEntity.UpdatedAt" /> audit stamp are defined once for this module and the lifecycle
///         authority alike. No operation here changes <see cref="CaseEntity.CaseStatus" />; that belongs to the
///         lifecycle authority alone.
///     </para>
///     <para>
///         No operation here chooses a record identifier. Where a table generates its own key the database
///         assigns it and the module returns it; where a table does not, that is missing infrastructure and it
///         surfaces as the database's own error rather than being papered over in application code.
///     </para>
/// </remarks>
public sealed class CaseFile : ICaseFile
{
    private readonly IDbContextFactory<SentinelCoreDBContext> _dbContextFactory;





    /// <summary>
    ///     The <see cref="EF.Functions.Like" /> escape string used for search input.
    /// </summary>
    private const string LikeEscapePattern = "\\";





    /// <summary>
    ///     Initializes a new instance of the <see cref="CaseFile" /> class.
    /// </summary>
    /// <param name="dbContextFactory">
    ///     Factory that creates a short-lived <see cref="SentinelCoreDBContext" /> per operation.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="dbContextFactory" /> is <see langword="null" />.</exception>
    public CaseFile(IDbContextFactory<SentinelCoreDBContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory ?? throw new ArgumentNullException(nameof(dbContextFactory));
    }





    /// <summary>
    ///     Stores the investigation report on the case, replacing any report already stored there.
    /// </summary>
    /// <param name="caseId">The case the report belongs to.</param>
    /// <param name="report">The report text. It must carry visible content.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The number of characters stored.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="caseId" /> is not positive.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="report" /> is empty or whitespace.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the case does not exist.</exception>
    public async Task<int> RecordReportAsync(int caseId, string report, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(caseId);
        // A blank report would overwrite a good one with nothing, so it is refused rather than stored.
        ArgumentException.ThrowIfNullOrWhiteSpace(report);

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        CaseEntity record = await CaseRow.OpenForWriteAsync(db, caseId, cancellationToken).ConfigureAwait(false);

        record.RawReport = report;
        await ResolveReportAsync(db, record, cancellationToken).ConfigureAwait(false);

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return report.Length;
    }





    /// <summary>
    ///     Appends an operator-facing note to the case's Case Transcript record.
    /// </summary>
    /// <param name="caseId">The case the note belongs to.</param>
    /// <param name="notes">The note text; <see langword="null" /> is stored as an empty entry.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>A task that completes when the note has been written.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="caseId" /> is not positive.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the case does not exist.</exception>
    public async Task AppendNotesAsync(int caseId, string? notes, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(caseId);

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        CaseEntity record = await CaseRow.OpenForWriteAsync(db, caseId, cancellationToken).ConfigureAwait(false);

        // Append-only: the stored transcript keeps every entry, each one stamped with when it was recorded.
        record.Notes += $"{DateTime.Now}: {notes ?? string.Empty}\n";

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }





    /// <summary>
    ///     Appends an Evidence item to the case.
    /// </summary>
    /// <param name="caseId">The case the evidence belongs to.</param>
    /// <param name="evidence">The evidence to record.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The record identifier assigned to the stored evidence.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="caseId" /> is not positive.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="evidence" /> is <see langword="null" />.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the case does not exist.</exception>
    public async Task<int> AppendEvidenceAsync(int caseId, Evidence evidence, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(caseId);
        ArgumentNullException.ThrowIfNull(evidence);

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        CaseEntity record = await CaseRow.OpenForWriteAsync(db, caseId, cancellationToken).ConfigureAwait(false);

        CaseReportEntity report = await ResolveReportAsync(db, record, cancellationToken).ConfigureAwait(false);

        EvidenceEntity entity = evidence.ToEntity();
        // Evidence is cited by a report, so the report scopes it; the caller supplies the case.
        entity.CaseReport = report;

        db.Evidences!.Add(entity);

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return entity.Id;
    }





    /// <summary>
    ///     Appends a Remediation recommendation to the case.
    /// </summary>
    /// <param name="caseId">The case the remediation belongs to.</param>
    /// <param name="remediation">The recommendation to attach.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The record identifier assigned to the stored remediation.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="caseId" /> is not positive.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="remediation" /> is <see langword="null" />.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the case does not exist.</exception>
    public async Task<int> AttachRemediationAsync(int caseId, Remediation remediation, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(caseId);
        ArgumentNullException.ThrowIfNull(remediation);

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        CaseEntity record = await CaseRow.OpenForWriteAsync(db, caseId, cancellationToken).ConfigureAwait(false);

        CaseReportEntity report = await ResolveReportAsync(db, record, cancellationToken).ConfigureAwait(false);

        RemediationEntity entity = remediation.ToEntity();
        // The recommendation is part of a report, so the report scopes it; the caller supplies the case.
        entity.CaseReport = report;

        db.Remediations!.Add(entity);

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return entity.Id;
    }





    /// <summary>
    ///     Reads the raw report stored on the case.
    /// </summary>
    /// <param name="caseId">The case whose report to read.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>
    ///     The stored report exactly as persisted, or <see langword="null" /> when the case does not exist or carries
    ///     no report.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="caseId" /> is not positive.</exception>
    public async Task<string?> GetReportAsync(int caseId, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(caseId);

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        string? report = await db.Cases!.AsNoTracking().Where(c => c.Id == caseId).Select(c => c.RawReport).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);

        return report;
    }





    /// <summary>
    ///     Reads the case summaries matching the supplied filters, one row per case, newest first.
    ///     With neither filter supplied, every case is returned.
    /// </summary>
    /// <param name="textSearch">
    ///     Free text to find in a case's report, notes, findings, or originating signal, or
    ///     <see langword="null" /> / empty to not filter by text. Interpreted as a contains match with the input
    ///     treated literally.
    /// </param>
    /// <param name="caseNumberSearch">
    ///     The case number to filter by: the full number when complete, a numeric prefix when partial, or
    ///     <see langword="null" /> / empty to not filter by number.
    /// </param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The matching case summaries, newest first.</returns>
    public async Task<IReadOnlyList<CaseReportSummary>> SearchReportsAsync(string? textSearch, string? caseNumberSearch, CancellationToken cancellationToken = default)
    {
        string? textPattern = BuildContainsPattern(textSearch);
        string? numberPrefix = string.IsNullOrWhiteSpace(caseNumberSearch) ? null : caseNumberSearch!.Trim();

        await using SentinelCoreDBContext db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        IQueryable<CaseEntity> query = db.Cases!.AsNoTracking();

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
            query = query.Where(c => EF.Functions.Like(c.RawReport, textPattern, LikeEscapePattern) || EF.Functions.Like(c.Notes, textPattern, LikeEscapePattern) || EF.Functions.Like(c.Findings, textPattern, LikeEscapePattern) || EF.Functions.Like(c.Signal!.SignalText, textPattern, LikeEscapePattern));
        }

        List<CaseReportSummary> summaries = await query.OrderByDescending(c => c.Id).Select(c => new CaseReportSummary(c.Id, (CaseStatus)c.CaseStatus, c.CreatedAt, c.UpdatedAt, c.RawReport != null && c.RawReport.Length > 0, (int?)c.RawReport!.Length ?? 0)).ToListAsync(cancellationToken).ConfigureAwait(false);

        return summaries;
    }





    /// <summary>
    ///     Builds a LIKE pattern that matches <paramref name="text" /> anywhere in a column, with the input treated
    ///     literally.
    /// </summary>
    /// <param name="text">The text to search for, or <see langword="null" /> / empty for no text filter.</param>
    /// <returns>The escaped contains pattern, or <see langword="null" /> when there is no text filter.</returns>
    private static string? BuildContainsPattern(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        string escaped = text.Trim().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_").Replace("[", @"\[");

        return $"%{escaped}%";
    }





    /// <summary>
    ///     Gets the report record the case's contents hang off, materialising it the first time the case accumulates
    ///     report content.
    /// </summary>
    /// <param name="db">The short-lived context the case row is tracked in.</param>
    /// <param name="record">The tracked case row.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The tracked report record the case's evidence and remediation belong to.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the case already references a report record that does not exist.
    /// </exception>
    /// <remarks>
    ///     A case carries at most one report record. When the case has not yet produced one, a new record is created
    ///     and linked through the navigation so the caller's <c>SaveChanges</c> inserts it in the right order; the
    ///     module never writes a foreign key it did not resolve.
    /// </remarks>
    private static async Task<CaseReportEntity> ResolveReportAsync(SentinelCoreDBContext db, CaseEntity record, CancellationToken cancellationToken)
    {
        if (record.ReportId is int reportId)
        {
            CaseReportEntity? existing = await db.CaseReports!.FirstOrDefaultAsync(r => r.Id == reportId, cancellationToken).ConfigureAwait(false);

            return existing ?? throw new InvalidOperationException($"Case '{record.Id}' references report '{reportId}', which does not exist.");
        }

        CaseReportEntity created = new();
        record.CaseReport = created;

        return created;
    }
}
