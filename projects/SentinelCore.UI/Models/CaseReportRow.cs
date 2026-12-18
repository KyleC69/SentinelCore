// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         CaseReportRow.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using SentinelCore.CaseFlowEngine.Contracts;
using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.UI.Models;





/// <summary>
///     One row of the report reader's case list, projected from a <see cref="CaseReportSummary" /> so
///     presentation-only values (such as the report-size display text) stay out of the persistence
///     contract.
/// </summary>
/// <param name="CaseId">The case identifier.</param>
/// <param name="Status">The case's current lifecycle status.</param>
/// <param name="CreatedAt">When the case was created.</param>
/// <param name="UpdatedAt">When the case was last written, or <see langword="null" /> when it never was.</param>
/// <param name="HasReport">Whether a non-empty raw report is stored on the case.</param>
/// <param name="ReportCharacters">The stored report's character count, or zero when there is no report.</param>
public sealed record CaseReportRow(int CaseId, CaseStatus Status, DateTime CreatedAt, DateTime? UpdatedAt, bool HasReport, int ReportCharacters)
{

    /// <summary>
    ///     The report-size text shown in the list, or an em dash when the case has no report.
    /// </summary>
    public string ReportDisplay
    {
        get => HasReport ? $"{ReportCharacters:N0} characters" : "—";
    }








    /// <summary>
    ///     Builds the list row for a case summary.
    /// </summary>
    /// <param name="summary">The persistence-layer summary to project.</param>
    /// <returns>The row presented in the report reader's case list.</returns>
    public static CaseReportRow FromSummary(CaseReportSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);

        return new(summary.CaseId, summary.Status, summary.CreatedAt, summary.UpdatedAt, summary.HasReport, summary.ReportCharacters);
    }
}
