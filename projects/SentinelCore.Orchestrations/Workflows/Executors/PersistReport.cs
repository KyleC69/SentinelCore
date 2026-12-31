// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         PersistReport.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using System.Globalization;

using Newtonsoft.Json;

using SentinelCore.CaseFlowEngine.Contracts;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Orchestrations.Contracts;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Terminal evidence sink. Consumes the synthesized evidence report produced by the investigation team
///     and saves it to the case record.
/// </summary>
/// <remarks>
///     The executor accepts a <see cref="ChatMessage" /> carrying the serialized <see cref="InvestigationObjective" />
///     because that is what <see cref="SubWorkflowExecutor" /> emits; MAF silently drops a message whose type no
///     handler accepts. The case identity is read from the run's shared state
///     (<see cref="WorkFlowStateKeys.CASE_ID" />) rather than trusted from the model-authored field, so a report is
///     never persisted against a case the run is not bound to. The report is persisted once and is never also
///     yielded; the body yields failure notices only, so a case cannot end up with no report and no explanation.
/// </remarks>
/// <param name="reporter">The system reporter for logging.</param>
/// <param name="caseFile">The case file that owns the case's report.</param>
/// <exception cref="ArgumentNullException">
///     Thrown when <paramref name="reporter" /> or <paramref name="caseFile" /> is
///     <see langword="null" />.
/// </exception>
[YieldsOutput(typeof(ChatMessage))]
public sealed partial class PersistReport(ISystemReporter reporter, ICaseFile caseFile) : Executor<ChatMessage>("PersistReport")
{

    private readonly ICaseFile _caseFile = caseFile ?? throw new ArgumentNullException(nameof(caseFile));
    private readonly ISystemReporter _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));








    /// <summary>
    ///     Persists the investigation report carried by the objective.
    /// </summary>
    /// <param name="message">The chat message carrying the serialized <see cref="InvestigationObjective" />.</param>
    /// <param name="context">The workflow context used to read the run's case id and to yield failure notices.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>
    ///     Anything that prevents persistence - a missing payload, unreadable JSON, no case id, an empty report, or a
    ///     failed write - is reported and yielded as an operator-visible notice, so a case never ends without either a
    ///     stored report or an explanation. Cancellation is the only failure that leaves this handler.
    /// </remarks>
    /// <exception cref="OperationCanceledException">
    ///     Thrown when <paramref name="cancellationToken" /> is cancelled.
    /// </exception>
    public override async ValueTask HandleAsync(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (message is null)
        {
            await ReportFailureAsync(context, "The investigation objective is missing, so there is no case report to persist.", null, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (string.IsNullOrWhiteSpace(message.Text))
        {
            await ReportFailureAsync(context, "The investigation objective carries no payload, so there is no case report to persist.", null, cancellationToken).ConfigureAwait(false);
            return;
        }

        InvestigationObjective? objective;
        try
        {
            objective = JsonConvert.DeserializeObject<InvestigationObjective>(message.Text);
        }
        catch (JsonException ex)
        {
            await ReportFailureAsync(context, "The investigation objective could not be read, so the case report was not persisted.", ex, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (objective is null)
        {
            await ReportFailureAsync(context, "The investigation objective was empty, so the case report was not persisted.", null, cancellationToken).ConfigureAwait(false);
            return;
        }

        int? caseId = await ResolveCaseIdAsync(objective, context, cancellationToken).ConfigureAwait(false);
        if (caseId is null)
        {
            await ReportFailureAsync(context, "The investigation objective carries no usable case id, so the case report was not persisted.", null, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (string.IsNullOrWhiteSpace(objective.CaseReport))
        {
            await ReportFailureAsync(context, $"The investigation produced no report for case {caseId.Value}, so nothing was persisted.", null, cancellationToken).ConfigureAwait(false);
            return;
        }

        try
        {
            // The Case File owns the write, its audit stamp, and the refusal of a case that does not exist;
            // this executor only decides which case the run is bound to.
            int stored = await _caseFile.RecordReportAsync(caseId.Value, objective.CaseReport, cancellationToken).ConfigureAwait(false);

            _reporter.ReportInfo($"[{Id}] Persisted the case report for case {caseId.Value} ({stored:N0} characters).");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ReportFailureAsync(context, $"The case report for case {caseId.Value} could not be persisted.", ex, cancellationToken).ConfigureAwait(false);
        }
    }








    /// <summary>
    ///     Reports a report that was not persisted and yields the same text to the operator.
    /// </summary>
    /// <param name="context">The workflow context used for yielding the notice.</param>
    /// <param name="text">The operator-facing explanation of why nothing was persisted.</param>
    /// <param name="exception">The failure to log alongside the notice, when one caused it.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private async ValueTask ReportFailureAsync(IWorkflowContext context, string text, Exception? exception, CancellationToken cancellationToken)
    {
        _reporter.ReportError(text, exception);

        await context.YieldOutputAsync(new ChatMessage(ChatRole.System, text), cancellationToken).ConfigureAwait(false);
    }








    /// <summary>
    ///     Resolves the case id the report belongs to, preferring the id the classifier published to shared state.
    /// </summary>
    /// <param name="objective">The objective whose reported case id is the fallback.</param>
    /// <param name="context">The workflow context holding the run's shared state.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The case id, or <see langword="null" /> when neither source carries a usable one.</returns>
    /// <remarks>
    ///     The run's shared state is authoritative because the classifier created the case and bound the run to it;
    ///     the objective's field is model-authored, so a mismatch is reported instead of being trusted.
    /// </remarks>
    private async ValueTask<int?> ResolveCaseIdAsync(InvestigationObjective objective, IWorkflowContext context, CancellationToken cancellationToken)
    {
        int runCaseId = await context.ReadStateAsync<int>(WorkFlowStateKeys.CASE_ID, "SharedState", cancellationToken).ConfigureAwait(false);

        bool declaresCaseId = int.TryParse(objective.CaseID, NumberStyles.Integer, CultureInfo.InvariantCulture, out int declaredCaseId) && declaredCaseId > 0;

        if (runCaseId > 0)
        {
            if (declaresCaseId && declaredCaseId != runCaseId)
            {
                _reporter.ReportWarning($"[{Id}] The investigation objective names case {declaredCaseId} but the run is bound to case {runCaseId}; persisting against the run's case.");
            }

            return runCaseId;
        }

        return declaresCaseId ? declaredCaseId : null;
    }
}
