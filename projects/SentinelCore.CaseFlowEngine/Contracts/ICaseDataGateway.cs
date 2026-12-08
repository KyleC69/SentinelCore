using SentinelCore.Contracts.CaseFlow;
using SentinelCore.Contracts.Cfe;




namespace SentinelCore.CaseFlowEngine.Contracts;




public sealed record CaseInput(
        int CaseId,
        CaseStatus CaseStatus,
        string Notes);


// DTOs that cross the persistence boundary must be immutable and carry no EF navigation properties. The EF entities are internal to the persistence layer and must never be exposed to callers outside this project.
public sealed record UploadReport(
        int CaseId,
        string Report);

public interface ICaseDataGateway
{
    Task<CaseInput?> GetInputAsync(
            int caseId,
            CancellationToken cancellationToken = default);




    Task UpsertCaseReportAsync(
            UploadReport command,
            CancellationToken cancellationToken = default);




    /// <summary>
    ///     Attaches the evidence item to the case, or updates the evidence record already on the
    ///     case when the item carries the record identifier of that existing evidence.
    /// </summary>
    /// <param name="caseId">The case the supporting object belongs to.</param>
    /// <param name="support">The evidence contract object to attach or update.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The record identifier of the attached or updated evidence.</returns>
    Task<int> UpsertCaseEvidenceAsync(
            int caseId,
            Evidence support,
            CancellationToken cancellationToken = default);




    /// <summary>
    ///     Attaches the remediation item to the case, or updates the remediation record already on
    ///     the case when the item carries the record identifier of that existing remediation.
    /// </summary>
    /// <param name="caseId">The case the supporting object belongs to.</param>
    /// <param name="support">The remediation contract object to attach or update.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The record identifier of the attached or updated remediation.</returns>
    Task<int> UpsertCaseRemediationAsync(
            int caseId,
            Remediation support,
            CancellationToken cancellationToken = default);




    /// <summary>
    ///     Replaces the operator-facing notes recorded on the specified case.
    /// </summary>
    /// <param name="caseId">The case identifier.</param>
    /// <param name="notes">The new notes content; <see langword="null" /> is stored as empty.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>A task that completes when the notes have been written.</returns>
    Task UpdateCaseNotesAsync(
            int caseId,
            string? notes,
            CancellationToken cancellationToken = default);

}

