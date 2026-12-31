// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         ICaseFile.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.CaseFlowEngine.Contracts;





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





/// <summary>
///     The accumulated contents of a <see cref="Case" />: its report, the notes appended to its
///     <strong>Case Transcript</strong>, its <strong>Evidence</strong>, and its <strong>Remediation</strong>.
/// </summary>
/// <remarks>
///     <para>
///         This module owns everything a case <em>accumulates</em> and nothing else. It never changes
///         <strong>Case Status</strong> — that belongs to the lifecycle authority alone — and it owns no
///         <strong>Signal</strong>, no <strong>Pattern Memory</strong>, and no <strong>Signal Whitelist</strong>.
///     </para>
///     <para>
///         Every write is intent-named and returns what the caller needs, so no caller has to open a context,
///         reload a case, stamp an audit timestamp, or know that a record identifier is allocated by hand.
///         A violated invariant — an absent case, a blank report — surfaces as an error at this boundary
///         rather than being repaired silently.
///     </para>
/// </remarks>
public interface ICaseFile
{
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
    Task<int> RecordReportAsync(int caseId, string report, CancellationToken cancellationToken = default);





    /// <summary>
    ///     Appends an operator-facing note to the case's <strong>Case Transcript</strong> record. Existing notes
    ///     are never replaced; the new content is added as a timestamped line.
    /// </summary>
    /// <param name="caseId">The case the note belongs to.</param>
    /// <param name="notes">The note text; <see langword="null" /> is stored as an empty entry.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>A task that completes when the note has been written.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="caseId" /> is not positive.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the case does not exist.</exception>
    Task AppendNotesAsync(int caseId, string? notes, CancellationToken cancellationToken = default);





    /// <summary>
    ///     Appends an <strong>Evidence</strong> item to the case.
    /// </summary>
    /// <remarks>
    ///     Append-only by design: evidence records what was observed, so a correction is a new observation, never
    ///     an edit of the old one. The case is taken from the parameter, so a record cannot land on the wrong case.
    /// </remarks>
    /// <param name="caseId">The case the evidence belongs to.</param>
    /// <param name="evidence">The evidence to record.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The record identifier the database assigned to the stored evidence.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="caseId" /> is not positive.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="evidence" /> is <see langword="null" />.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the case does not exist.</exception>
    Task<int> AppendEvidenceAsync(int caseId, Evidence evidence, CancellationToken cancellationToken = default);





    /// <summary>
    ///     Appends a <strong>Remediation</strong> recommendation to the case.
    /// </summary>
    /// <remarks>
    ///     The platform recommends; it never executes. The verification column is left alone because the
    ///     verification workflow, not the Case File, owns it.
    /// </remarks>
    /// <param name="caseId">The case the remediation belongs to.</param>
    /// <param name="remediation">The recommendation to attach.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The record identifier the database assigned to the stored remediation.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="caseId" /> is not positive.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="remediation" /> is <see langword="null" />.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the case does not exist.</exception>
    Task<int> AttachRemediationAsync(int caseId, Remediation remediation, CancellationToken cancellationToken = default);





    /// <summary>
    ///     Reads the raw report stored on the case.
    /// </summary>
    /// <param name="caseId">The case whose report to read.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>
    ///     The stored report exactly as persisted, or <see langword="null" /> when the case does not exist or
    ///     carries no report.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="caseId" /> is not positive.</exception>
    Task<string?> GetReportAsync(int caseId, CancellationToken cancellationToken = default);





    /// <summary>
    ///     Reads every case whose identifier, stored text, or report matches the supplied filters, one summary
    ///     row per case. With neither filter supplied, every case is returned.
    /// </summary>
    /// <remarks>
    ///     Matching happens in the database; the summaries never carry report content, so a full listing does not
    ///     materialize stored reports. Report text is matched as stored, without normalization.
    /// </remarks>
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
    Task<IReadOnlyList<CaseReportSummary>> SearchReportsAsync(string? textSearch, string? caseNumberSearch, CancellationToken cancellationToken = default);
}
