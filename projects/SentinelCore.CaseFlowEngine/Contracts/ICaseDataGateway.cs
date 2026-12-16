// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         ICaseDataGateway.cs
// Author: Kyle L. Crowder
// Build Num:  121603



using SentinelCore.Contracts.CaseFlow;
using SentinelCore.Contracts.Cfe;




namespace SentinelCore.CaseFlowEngine.Contracts;





public sealed record CaseInput(int CaseId, CaseStatus CaseStatus, string Notes);





// DTOs that cross the persistence boundary must be immutable and carry no EF navigation properties. The EF entities are internal to the persistence layer and must never be exposed to callers outside this project.
public sealed record UploadReport(int CaseId, string Report);





/// <summary>
///     The identifying summary of a case as shown in the report-reading list. It carries no report
///     content, so listing every case never materializes the stored reports themselves.
/// </summary>
/// <param name="CaseId">The case identifier.</param>
/// <param name="Status">The case's current lifecycle status.</param>
/// <param name="CreatedAt">When the case was created.</param>
/// <param name="UpdatedAt">When the case was last written, or <see langword="null" /> when it never was.</param>
/// <param name="HasReport">Whether a non-empty raw report is stored on the case.</param>
/// <param name="ReportCharacters">The stored report's character count, or zero when there is no report.</param>
public sealed record CaseReportSummary(int CaseId, CaseStatus Status, DateTime CreatedAt, DateTime? UpdatedAt, bool HasReport, int ReportCharacters);





public interface ICaseDataGateway
{



    /// <summary>
    ///     Reads the raw report stored on the specified case.
    /// </summary>
    /// <param name="caseId">The case whose report to read.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>
    ///     The stored report exactly as persisted, or <see langword="null" /> when the case does not exist or carries no
    ///     report.
    /// </returns>
    Task<string?> GetCaseReportAsync(int caseId, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Reads every case whose identifier, stored text, or report matches the supplied filters, one
    ///     summary row per case. With neither filter supplied, every case is returned.
    /// </summary>
    /// <remarks>
    ///     Matching happens in the database; the summaries never carry report content, so a full listing
    ///     does not materialize stored reports. Report text is matched as stored, without normalization.
    /// </remarks>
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
    Task<IReadOnlyList<CaseReportSummary>> SearchCaseReportsAsync(string? textSearch, string? caseNumberSearch, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Replaces the operator-facing notes recorded on the specified case.
    /// </summary>
    /// <param name="caseId">The case identifier.</param>
    /// <param name="notes">The new notes content; <see langword="null" /> is stored as empty.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>A task that completes when the notes have been written.</returns>
    Task UpdateCaseNotesAsync(int caseId, string? notes, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Attaches the evidence item to the case, or updates the evidence record already on the
    ///     case when the item carries the record identifier of that existing evidence.
    /// </summary>
    /// <param name="caseId">The case the supporting object belongs to.</param>
    /// <param name="support">The evidence contract object to attach or update.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The record identifier of the attached or updated evidence.</returns>
    Task<int> UpsertCaseEvidenceAsync(int caseId, Evidence support, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Attaches the remediation item to the case, or updates the remediation record already on
    ///     the case when the item carries the record identifier of that existing remediation.
    /// </summary>
    /// <param name="caseId">The case the supporting object belongs to.</param>
    /// <param name="support">The remediation contract object to attach or update.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The record identifier of the attached or updated remediation.</returns>
    Task<int> UpsertCaseRemediationAsync(int caseId, Remediation support, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Persists the investigation report for the specified case, overwriting any report
    ///     previously stored on the case.
    /// </summary>
    /// <param name="command">The report to persist.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>A task that completes when the report has been written.</returns>
    Task UpsertCaseReportAsync(UploadReport command, CancellationToken cancellationToken = default);
}