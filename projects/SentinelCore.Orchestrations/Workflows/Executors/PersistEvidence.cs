// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         PersistEvidence.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.Contracts.Abstractions;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Terminal evidence sink. Consumes the synthesized evidence report produced by the investigation team
///     and makes it visible to the operator; persistence is the pending implementation behind this seam.
/// </summary>
/// <remarks>
///     The executor accepts <see cref="ChatMessage" /> because that is what
///     <see cref="SubWorkflowExecutor" /> emits; MAF silently drops a message whose type no handler accepts.
///     Egress is the envelope's job, so the report is sent once by the continue outcome and is never also
///     yielded by the body — the double emission this executor previously produced.
/// </remarks>
[YieldsOutput(typeof(ChatMessage))]
[SendsMessage(typeof(ChatMessage))]
public sealed partial class PersistEvidence : SentinelExecutorBase
{

    /// <summary>
    ///     Initializes a new instance of the <see cref="PersistEvidence" /> class.
    /// </summary>
    /// <param name="reporter">The system reporter for logging.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="reporter" /> is <see langword="null" />.</exception>
    public PersistEvidence(ISystemReporter reporter) : base("PersistEvidence", reporter, ExecutorOutputPolicy.CreateExplicitEgress())
    {
    }








    /// <summary>
    ///     Handles evidence persistence. Tracing, reporting, null validation, and egress are owned by the
    ///     <see cref="SentinelExecutorBase" /> envelope; the body only implements the persistence behavior
    ///     (currently a pass-through that exposes the case attribution it now receives).
    /// </summary>
    /// <param name="report">The case-attributed evidence report produced by the sub-workflow.</param>
    /// <param name="context">The workflow context for shared-state updates.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The report carrier, passed through unchanged (stub).</returns>
    /// <remarks>
    ///     The executor accepts <see cref="InvestigationReport" /> because that is what
    ///     <see cref="SubWorkflowExecutor" /> emits (ADR-0003); MAF silently drops a message whose type no
    ///     handler accepts. Case attribution arrives typed on the payload; the persistence implementation
    ///     will consume <see cref="InvestigationReport.CaseId" />.
    /// </remarks>
    [MessageHandler]
    public async ValueTask HandleInvestigationReportAsync(InvestigationReport? report, IWorkflowContext context, CancellationToken cancellationToken)
    {
        await this.RunAsync<InvestigationReport?, InvestigationReport>(report, context, (_, _) =>
        {
            // The envelope validated non-null input before invoking this body.
            InvestigationReport attributedReport = report!;

            Reporter.ReportInfo($"[{Id}] PersistEvidence stub — evidence report for case {attributedReport.CaseId} passed through.");

            return new ValueTask<StepOutcome<InvestigationReport>>(StepOutcome<InvestigationReport>.Continue(attributedReport));
        }, "⚠️ The evidence report could not be persisted.", cancellationToken).ConfigureAwait(false);
    }




}
