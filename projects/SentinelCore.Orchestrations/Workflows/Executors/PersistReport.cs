// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         PersistReport.cs
// Author: Kyle L. Crowder
// Build Num:  121401



using Newtonsoft.Json;

using SentinelCore.CaseFlowEngine.Contracts;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Orchestrations.Contracts;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Terminal evidence sink. Consumes the synthesized evidence report produced by the investigation team
///     and saves it to the database.
/// </summary>
/// <remarks>
///     The executor accepts <see cref="InvestigationObjective" /> because that is what
///     <see cref="SubWorkflowExecutor" /> emits; MAF silently drops a message whose type no handler accepts.
///     Egress is the envelope's job, so the report is sent once by the continue outcome and is never also
///     yielded by the body — the double emission this executor previously produced.
/// </remarks>
/// <param name="reporter">The system reporter for logging.</param>
/// <param name="caseData">The case data gateway for accessing case data.</param>
/// <exception cref="ArgumentNullException">
///     Thrown when <paramref name="reporter" /> or <paramref name="caseData" /> is
///     <see langword="null" />.
/// </exception>
[YieldsOutput(typeof(ChatMessage))]
public sealed partial class PersistReport(ISystemReporter reporter, ICaseDataGateway caseData) : Executor<ChatMessage>("PersistReport")
{

    private readonly ICaseDataGateway _caseData = caseData ?? throw new ArgumentNullException(nameof(caseData));
    private readonly ISystemReporter _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));








    /// <summary>
    ///     Persists the investigation report carried by the objective; a missing objective or report is yielded to the
    ///     operator as a notice.
    /// </summary>
    /// <param name="objective">The investigation objective produced by the team.</param>
    /// <param name="context">The workflow context used to yield notices.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public override async ValueTask HandleAsync(ChatMessage message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        if (message is null)
        {
            _reporter.ReportError("Investigation objective is null.");
            await context.YieldOutputAsync(new ChatMessage(ChatRole.System, "Investigation objective is null.")).ConfigureAwait(false);
        }

        try
        {
            InvestigationObjective? obj = JsonConvert.DeserializeObject<InvestigationObjective>(message.Text);

            if (string.IsNullOrEmpty(message.Text))
            {
                _reporter.ReportError("Investigation did not produce a report. Objective has no report to persist.");
                await context.YieldOutputAsync(new ChatMessage(ChatRole.System, "Investigation did not produce a report. Objective has no report to persist.")).ConfigureAwait(false);

            }

            await _caseData.UpsertCaseReportAsync(new UploadReport(int.Parse(obj.CaseID), obj.CaseReport), cancellationToken).ConfigureAwait(false);
            _reporter.ReportDebug("Successfully upserted case report for case " + message);

        }
        catch (Exception)
        {

            _reporter.ReportError("Failed to upsert case report for case " + message);
        }


        _reporter.ReportInfo("Workflow terminated successfully");
        return;
    }
}
