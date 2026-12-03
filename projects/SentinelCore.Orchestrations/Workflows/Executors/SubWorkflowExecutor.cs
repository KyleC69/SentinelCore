// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         SubWorkflowExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using Microsoft.Agents.AI.Workflows.Specialized.Magentic;

using SentinelCore.CaseFlowEngine.Infrastructure;
using SentinelCore.Contracts.Abstractions;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Runs the evidence-gathering sub-workflow to completion and reports a digest of its
///     stream: participant deltas, plan/ledger updates, and errors are surfaced per-participant
///     through the reporter; the final output list is yielded as a user-visible report.
/// </summary>
[YieldsOutput(typeof(ChatMessage))]
public sealed partial class SubWorkflowExecutor : SentinelExecutorBase
{
    private readonly Workflow _evidence;








    /// <summary>
    ///     Initializes a new instance of the <see cref="SubWorkflowExecutor" /> class.
    /// </summary>
    /// <param name="evidenceGather">The evidence-gathering workflow to execute; must not be null.</param>
    /// <param name="reporter">The system reporter for streaming sub-workflow diagnostics.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="evidenceGather" /> is <see langword="null" />.</exception>
    public SubWorkflowExecutor(Workflow? evidenceGather, ISystemReporter reporter) : base("SubWorkflowExecutor", reporter, ExecutorOutputPolicy.CreateExplicitYieldsOnly())
    {
        _evidence = evidenceGather ?? Throw.IfNull(evidenceGather);
    }








    /// <summary>
    ///     Runs the evidence-gathering sub-workflow. Tracing, reporting, null validation,
    ///     cancellation propagation, and fault handling are owned by the
    ///     <see cref="SentinelExecutorBase" /> envelope; the body drives the sub-run loop.
    /// </summary>
    /// <param name="message">The input message starting the sub-workflow.</param>
    /// <param name="context">The workflow context for output yielding.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The final sub-workflow output rendered as a report message.</returns>
    [MessageHandler]
    public async ValueTask<ChatMessage> HandleMessageAsync(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        return await this.RunAsync<ChatMessage?, ChatMessage>(message, context, async (ctx, ct) =>
                {
                    // The envelope validated non-null input before invoking this body.
                    ChatMessage inbound = message!;

                    await using StreamingRun run = await InProcessExecution.RunStreamingAsync(_evidence, inbound, cancellationToken: ct).ConfigureAwait(false);
                    await run.TrySendMessageAsync(new TurnToken(emitEvents: true)).AsTask().WaitAsync(ct).ConfigureAwait(false);

                    string? lastResponseId = null;
                    WorkflowOutputEvent? finalOutput = null;

                    await foreach (WorkflowEvent workflowEvent in run.WatchStreamAsync(false, ct))
                    {
                        switch (workflowEvent)
                        {
                            case AgentResponseUpdateEvent updateEvent:
                                // Stream per-participant deltas. Group by ResponseId / MessageId / ExecutorId so
                                // each new contiguous response prints its executor header once.
                                string responseId = updateEvent.Update.ResponseId ?? updateEvent.Update.MessageId ?? updateEvent.ExecutorId;
                                if (!string.Equals(responseId, lastResponseId, StringComparison.Ordinal))
                                {
                                    if (lastResponseId is not null)
                                    {
                                        Reporter.ReportDebug("");
                                    }

                                    Reporter.ReportDebug($"- {updateEvent.ExecutorId}: ");
                                    lastResponseId = responseId;
                                }

                                Reporter.ReportDebug(updateEvent.Update.Text);
                                break;

                            case MagenticPlanCreatedEvent planCreated:
                                Reporter.ReportDebug($"\\n[Magentic Initial Plan]\\n{planCreated.FullTaskLedger.Text}");
                                break;

                            case MagenticReplannedEvent replanned:
                                Reporter.ReportDebug($"\\n[Magentic Replanned]\\n{replanned.FullTaskLedger.Text}");
                                break;

                            case MagenticProgressLedgerUpdatedEvent progressUpdated:
                                MagenticProgressLedger ledger = progressUpdated.ProgressLedger;
                                Reporter.ReportDebug($"\\n[Magentic Progress Ledger] satisfied={ledger.IsRequestSatisfied}, " + $"inLoop={ledger.IsInLoop}, progressing={ledger.IsProgressBeingMade}, " + $"nextSpeaker={ledger.NextSpeaker}, instruction={ledger.InstructionOrQuestion}");
                                break;

                            case WorkflowOutputEvent outputEvent when outputEvent.Is<List<ChatMessage>>():
                                finalOutput = outputEvent;
                                break;

                            case WorkflowErrorEvent workflowError:
                                Reporter.ReportDebug(workflowError.Exception?.ToString() ?? "Unknown workflow error.");
                                break;

                            case ExecutorFailedEvent executorFailed:
                                Reporter.ReportDebug($"Executor '{executorFailed.ExecutorId}' failed: " + (executorFailed.Data?.ToString() ?? "unknown error"));
                                break;
                        }
                    }

                    RunStatus status = await run.GetStatusAsync(ct).ConfigureAwait(false);

                    ChatMessage report = new(ChatRole.User, finalOutput?.Data?.ToString() ?? string.Empty);
                    await ctx.YieldOutputAsync(report, ct).ConfigureAwait(false);
                    return report;
                }, static _ => new ChatMessage(ChatRole.User, "The evidence-gathering run could not produce a report."), cancellationToken)
                .ConfigureAwait(false);
    }
}