// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         SubWorkflowExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using System.Text;

using Microsoft.Agents.AI.Workflows.Specialized.Magentic;

using Newtonsoft.Json;

using SentinelCore.CaseFlowEngine.Infrastructure;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Contracts;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
/// Executes the evidence-gathering sub-workflow to completion, rendering its artifacts such as
/// participant responses, Magnetic plan/ledger blocks, and the final conversation transcript.
///     These artifacts are output to the console, the reporter, and the Debug window; the sub-run's
///     final output becomes the user-visible report.
/// </summary>
/// <remarks>
/// <para>
/// The executor processes the typed <see cref="InvestigationObjective" /> provided by the classifier,
/// rendering it into the sub-run's task message. MAF ensures that messages are delivered only to
/// executors declaring the appropriate type, so this handler is the team's single entry point.
/// </para>
/// <para>
/// The sub-workflow is executed once: the objective is queued, the turn token initiates the team, and the
/// stream is monitored until completion. MAF concludes the stream when the team finishes.
/// This executor does not respond to requests: no catalog function requires approval, and an
/// unexecuted tool call is treated as a fact about the team's turn rather than a decision for the host.
/// </para>
/// </remarks>
[YieldsOutput(typeof(ChatMessage))]
[SendsMessage(typeof(InvestigationReport))]
public sealed partial class SubWorkflowExecutor : SentinelExecutorBase
{
    private readonly Workflow _evidence;








    /// <summary>
    ///     Initializes a new instance of the <see cref="SubWorkflowExecutor" /> class.
    /// </summary>
    /// <param name="evidenceGather">The evidence-gathering workflow to execute; must not be null.</param>
    /// <param name="reporter">The system reporter for streaming sub-workflow diagnostics.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="evidenceGather" /> is <see langword="null" />.</exception>
    public SubWorkflowExecutor(Workflow? evidenceGather, ISystemReporter reporter) : base("SubWorkflowExecutor", reporter, ExecutorOutputPolicy.CreateExplicitEgress())
    {
        _evidence = evidenceGather ?? throw new ArgumentNullException(nameof(evidenceGather));
    }








    /// <summary>
    ///     Runs the evidence-gathering sub-workflow on the case-bound objective the classifier produced.
    /// </summary>
    /// <param name="assignment">The case-attributed objective to investigate.</param>
    /// <param name="context">The workflow context for output yielding.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The final sub-workflow output rendered as a case-attributed report message.</returns>
    /// <remarks>
    ///     The classifier hands over a typed <see cref="InvestigationAssignment" />, and MAF routes a
    ///     message only to executors that declare its type, so this handler is what makes the
    ///     classification edge deliver at all. The team is an agent workflow and cannot read the
    ///     workflow-internal carrier, so only the objective is rendered into the first message of the
    ///     sub-run; the case id travels to persistence on the report carrier.
    /// </remarks>
    [MessageHandler]
    public async ValueTask HandleAssignmentAsync(InvestigationAssignment? assignment, IWorkflowContext context, CancellationToken cancellationToken) =>
            await RunEvidenceAsync(assignment, context, cancellationToken).ConfigureAwait(false);






    private async ValueTask RunEvidenceAsync<TInput>(TInput? input, IWorkflowContext context, CancellationToken cancellationToken)
    {
        await this.RunAsync<TInput, InvestigationReport>(input, context, async (ctx, ct) =>
                {
                    // The sub-run owns its own budget: a stalled team surfaces as a named sub-workflow
                    // timeout (envelope TimeoutException branch) instead of silently draining the
                    // run-wide ExecutionTimeout and cancelling the whole workflow. The linked source
                    // also carries the executor's cancellation to the sub-run.
                    using CancellationTokenSource subRunCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    subRunCts.CancelAfter(WorkflowBase.SubWorkflowTimeout);

                    // The envelope validated non-null input before invoking this body.
                    InvestigationAssignment assignment = (InvestigationAssignment)(object)input!;

                    // The team is an agent workflow and cannot read the workflow-internal carrier:
                    // render only the objective as the sub-run's task message.
                    ChatMessage inbound = new ChatMessage(ChatRole.User, JsonConvert.SerializeObject(assignment.Objective));

                    await using StreamingRun run = await InProcessExecution.RunStreamingAsync(_evidence, inbound, cancellationToken: subRunCts.Token).ConfigureAwait(false);

                    // Aggregate streamed deltas into complete responses keyed by the response identity
                    // so each participant response is rendered once, instead of shreds per token.
                    // Declared outside the try so the report-building code below can still read them after
                    // a budget timeout aborts the stream.
                    List<(string ExecutorId, StringBuilder Text)> responses = [];
                    Dictionary<string, StringBuilder> responseIndex = new(StringComparer.Ordinal);
                    string? lastResponseId = null;
                    WorkflowOutputEvent? finalOutput = null;
                    bool hadErrors = false;

                    // Pending external requests are turn boundaries, not terminal emptiness: the sub-run is
                    // paused awaiting a response and its completed turns remain the investigation's evidence.
                    // Track them so the outcome step keeps the run alive and reports the pause.
                    bool hasPendingRequests = false;

                    try
                    {
                        bool turnAccepted = await run.TrySendMessageAsync(new TurnToken(emitEvents: true)).AsTask().WaitAsync(ct).ConfigureAwait(false);

                        if (!turnAccepted)
                        {
                            // A sub-workflow that schedules its work from the queued input rejects the token.
                            Reporter.ReportDebug($"[{Id}] The sub-workflow rejected the turn token; it schedules its work from the queued input.");
                        }

                        await foreach (WorkflowEvent workflowEvent in run.WatchStreamAsync(false, subRunCts.Token))
                        {
                        switch (workflowEvent)
                        {
                            case AgentResponseUpdateEvent updateEvent:
                                string responseId = updateEvent.Update.ResponseId ?? updateEvent.Update.MessageId ?? updateEvent.ExecutorId;
                                if (!responseIndex.TryGetValue(responseId, out StringBuilder? response))
                                {
                                    response = new StringBuilder();
                                    responseIndex.Add(responseId, response);
                                    responses.Add((updateEvent.ExecutorId, response));
                                }

                                lastResponseId = responseId;
                                response.Append(updateEvent.Update.Text);
                                break;

                            case MagenticPlanCreatedEvent planCreated:
                                WorkflowBase.WriteMagenticMessage("Initial Plan", planCreated.FullTaskLedger.Text);
                                Reporter.ReportInfo($"[Magentic Initial Plan]{Environment.NewLine}{planCreated.FullTaskLedger.Text}");
                                break;

                            case MagenticReplannedEvent replanned:
                                WorkflowBase.WriteMagenticMessage("Replanned", replanned.FullTaskLedger.Text);
                                Reporter.ReportInfo($"[Magentic Replanned]{Environment.NewLine}{replanned.FullTaskLedger.Text}");
                                break;

                            case MagenticProgressLedgerUpdatedEvent progressUpdated:
                                MagenticProgressLedger ledger = progressUpdated.ProgressLedger;
                                string ledgerSummary = $"satisfied={ledger.IsRequestSatisfied}, inLoop={ledger.IsInLoop}, progressing={ledger.IsProgressBeingMade}, nextSpeaker={ledger.NextSpeaker}, instruction={ledger.InstructionOrQuestion}";
                                WorkflowBase.WriteMagenticMessage("Progress Ledger", ledgerSummary);
                                Reporter.ReportInfo($"[Magentic Progress Ledger] {ledgerSummary}");
                                break;



                            // A pending external request is a turn boundary: the sub-run is paused awaiting a
                            // response this host has not supplied. Name the port and the request shape so the
                            // pause is diagnosable from the log; this run must not halt for it.
                            case RequestInfoEvent requestInfo:
                                hasPendingRequests = true;
                                Reporter.ReportWarning($"[{Id}] The evidence-gathering sub-run is awaiting an external response: port '{requestInfo.Request.PortInfo.PortId}', request type '{requestInfo.Request.PortInfo.RequestType}'.");
                                break;

                            // Every output event is a candidate: the sub-run's terminal output may be a
                            // transcript, a single message, an agent response, or plain text, and the last
                            // one observed wins. Agent-shaped events are matched by the cases above, so this
                            // case only sees the non-streaming shapes.
                            case WorkflowOutputEvent outputEvent:
                                finalOutput = outputEvent;
                                break;

                            case WorkflowErrorEvent workflowError:
                                hadErrors = true;
                                Reporter.ReportWarning($"The evidence-gathering sub-workflow raised a workflow error: {workflowError.Exception?.Message ?? "unknown error"}");
                                break;

                            case ExecutorFailedEvent executorFailed:
                                hadErrors = true;
                                Reporter.ReportWarning($"The evidence-gathering sub-workflow executor '{executorFailed.ExecutorId}' failed: " + (executorFailed.Data?.ToString() ?? "unknown error"));
                                break;
                        }
                        }
                    }
                    catch (OperationCanceledException oce) when (!ct.IsCancellationRequested)
                    {
                        // Only the sub-run's own budget can cancel the linked source without the executor's
                        // token: report a named stall and resolve to the envelope's timeout taxonomy so the
                        // fault is attributed to the team, not to the run-wide budget.
                        Reporter.ReportError($"[{Id}] The evidence-gathering sub-workflow did not finish within its {WorkflowBase.SubWorkflowTimeout.TotalMinutes:0}-minute sub-workflow budget (stall) and was cancelled.", oce);
                        throw new TimeoutException($"The evidence-gathering sub-workflow exceeded its {WorkflowBase.SubWorkflowTimeout.TotalMinutes:0}-minute budget.", oce);
                    }




                    List<ChatMessage>? transcript = null;
                    string reportText = string.Empty;

                    switch (finalOutput?.Data)
                    {
                        case List<ChatMessage> messages:
                            transcript = messages;
                            break;

                        case IReadOnlyList<ChatMessage> readOnlyMessages:
                            transcript = [.. readOnlyMessages];
                            break;

                        case ChatMessage message:
                            transcript = [message];
                            break;

                        case AgentResponse agentResponse:
                            transcript = [.. agentResponse.Messages];
                            reportText = agentResponse.Text;
                            break;

                        case string text:
                            reportText = text;
                            break;
                    }

                    if (string.IsNullOrWhiteSpace(reportText) && transcript is { Count: > 0 })
                    {
                        reportText = transcript[^1].Text;
                    }

                    // The Magentic team answers through the report writer's final response. A streamed
                    // participant response is never accepted as a substitute for that final report; when the
                    // sub-run yields no final output the report stays empty and the outcome step below decides
                    // between reporting the pause and reporting emptiness.

                    // Pause diagnostics: the terminal run status is a fact about the run's turn boundary.
                    RunStatus status = await run.GetStatusAsync(ct).ConfigureAwait(false);
                    Reporter.ReportDebug($"[{Id}] Sub-run ended in status {status}.");

                    WorkflowBase.WriteFinalTranscriptToDebugWindow(transcript, reportText);

                    string transcriptBanner = new('=', 80);
                    StringBuilder transcriptRender = new();
                    transcriptRender.AppendLine(transcriptBanner);
                    transcriptRender.AppendLine("=== Final Conversation Transcript ===");
                    transcriptRender.AppendLine(transcriptBanner);
                    transcriptRender.AppendLine();

                    if (transcript is { Count: > 0 })
                    {
                        foreach (ChatMessage transcriptMessage in transcript)
                        {
                            transcriptRender.AppendLine($"{transcriptMessage.AuthorName ?? transcriptMessage.Role.ToString()}: {transcriptMessage.Text}");
                            transcriptRender.AppendLine();
                        }
                    }
                    else
                    {
                        transcriptRender.AppendLine("(the evidence-gathering run produced no conversation transcript)");
                        transcriptRender.AppendLine();
                    }

                    Console.WriteLine(transcriptRender.ToString());
                    Reporter.ReportInfo(transcriptRender.ToString());

                    if (transcript is null && hadErrors)
                    {
                        // Errors occurred and the sub-run produced no output: surface as a fault so the
                        // envelope reports it richly and the caller receives the fallback report.
                        throw new InvalidOperationException("The evidence-gathering sub-workflow failed and produced no final output.");
                    }

                    if (hadErrors)
                    {
                        Reporter.ReportWarning("The evidence-gathering sub-workflow completed with errors; the produced report may be incomplete.");
                    }
                    else if (transcript is null && !hasPendingRequests)
                    {
                        Reporter.ReportWarning("The evidence-gathering sub-workflow completed without errors but produced no final output; the report is empty.");
                    }

                    // A pending external request is a turn boundary, not a failure: the run keeps its report
                    // (possibly empty) so the investigation's completed turns survive and the case is marked
                    // for re-assessment downstream. Halt remains reserved for genuine faults only.
                    ChatMessage report = new(ChatRole.Assistant, reportText);
                    return StepOutcome<InvestigationReport>.Continue(new InvestigationReport(assignment.CaseId, report));
                }, "⚠️ The evidence-gathering run could not produce a report; the investigation stopped here.", cancellationToken)
                .ConfigureAwait(false);
    }
}
