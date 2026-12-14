// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         ICaseFlowEngine.cs
// Author: Kyle L. Crowder
// Build Num:  121307



using SentinelCore.Contracts.CaseFlow;
using SentinelCore.Contracts.Cfe;




namespace SentinelCore.CaseFlowEngine.Lifecycle;





public interface ICaseFlowEngine
{
    /// <summary>
    ///     Advances a case to the specified state.
    /// </summary>
    /// <param name="caseId">The case identifier.</param>
    /// <param name="status">The target status.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task AdvanceCaseAsync(int caseId, CaseStatus status, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Creates a new case from a user request.
    /// </summary>
    /// <param name="signal">The signal that triggered the case.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The created case identifier.</returns>
    Task<int> CreateCaseAsync(Signal signal, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Returns the statuses a case in the given status may legally transition to.
    /// </summary>
    /// <param name="status">The current status of the case.</param>
    /// <returns>A read-only list of the statuses reachable from <paramref name="status" />.</returns>
    IReadOnlyList<CaseStatus> GetAllowedTransitions(int status);








    /// <summary>
    ///     Retrieves a case by its unique identifier.
    /// </summary>
    /// <param name="caseId">The case identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The matching case contract object, or <c>null</c> if not found.</returns>
    Task<Case?> GetCaseByIdAsync(int caseId, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Returns the number of cases currently in the specified <paramref name="status" />.
    /// </summary>
    /// <param name="status">The case status to count.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The count of cases matching the given status.</returns>
    Task<int> GetCaseCountByStatusAsync(CaseStatus status, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Returns the count of cases in every status in a single grouped query.
    ///     Statuses with no cases are included with a count of zero.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A read-only dictionary mapping each case status to its case count.</returns>
    Task<IReadOnlyDictionary<CaseStatus, int>> GetCaseStatusCountsAsync(CancellationToken cancellationToken = default);
}