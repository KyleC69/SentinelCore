// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         SubWorkflowExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using System.Text;

using Microsoft.Agents.AI.Workflows.Specialized.Magentic;

using SentinelCore.CaseFlowEngine.Infrastructure;
using SentinelCore.Contracts.Abstractions;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Runs the evidence-gathering sub-workflow to completion and renders its artifacts:
///     complete participant responses, Magentic plan/ledger blocks, and the final conversation
///     transcript are rendered to the console, the reporter, and the Debug window; the last
///     transcript message is yielded as the user-visible report.
/// </summary>
[YieldsOutput(typeof(ChatMessage))]
[SendsMessage(typeof(ChatMessage))]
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
    public async ValueTask HandleMessageAsync(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        await this.RunAsync<ChatMessage?, ChatMessage>(message, context, async (ctx, ct) =>
                {
                    // The envelope validated non-null input before invoking this body.
                    ChatMessage inbound = message!;

                    await using StreamingRun run = await InProcessExecution.RunStreamingAsync(_evidence, inbound, cancellationToken: ct).ConfigureAwait(false);
                    await run.TrySendMessageAsync(new TurnToken(emitEvents: true)).AsTask().WaitAsync(ct).ConfigureAwait(false);

                    // Aggregate streamed deltas into complete responses keyed by the response identity
                    // so each participant response is rendered once, instead of shreds per token.
                    List<(string ExecutorId, StringBuilder Text)> responses = [];
                    Dictionary<string, StringBuilder> responseIndex = new(StringComparer.Ordinal);
                    string? lastResponseId = null;
                    WorkflowOutputEvent? finalOutput = null;
                    bool hadErrors = false;

                    await foreach (WorkflowEvent workflowEvent in run.WatchStreamAsync(false, ct))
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

                            // Every output event is a candidate: the sub-run's terminal output may be a
                            // transcript, a single message, an agent response, or plain text, and the last
                            // one observed wins. Agent-shaped events are matched by the cases above, so this
                            // case only sees the non-streaming shapes.
                            case WorkflowOutputEvent outputEvent:
                                finalOutput = outputEvent;
                                break;

                            case WorkflowErrorEvent workflowError:
                                hadErrors = true;
                                Reporter.ReportError("The evidence-gathering sub-workflow raised a workflow error.", workflowError.Exception);
                                break;

                            case ExecutorFailedEvent executorFailed:
                                hadErrors = true;
                                Reporter.ReportError($"The evidence-gathering sub-workflow executor '{executorFailed.ExecutorId}' failed: " + (executorFailed.Data?.ToString() ?? "unknown error"));
                                break;
                        }
                    }

                    // Render each complete participant response once to the console and the reporter.
                    foreach ((string executorId, StringBuilder response) in responses)
                    {
                        if (string.IsNullOrWhiteSpace(response.ToString()))
                        {
                            continue;
                        }

                        Console.WriteLine($"[{executorId}]");
                        Console.WriteLine(response.ToString());
                        Console.WriteLine();

                        Reporter.ReportInfo($"[{executorId}] Response:{Environment.NewLine}{response}");
                    }

                    // Normalize whatever shape the sub-run surfaced into a transcript plus report text.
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

                    if (string.IsNullOrWhiteSpace(reportText) && lastResponseId is not null && responseIndex.TryGetValue(lastResponseId, out StringBuilder? streamedResponse))
                    {
                        // The Magentic team answers through the manager's synthesized final message, which is
                        // never surfaced as a workflow output, so the last streamed participant response is the
                        // report. This mirrors the reference harness.
                        reportText = streamedResponse.ToString();
                    }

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
                        Reporter.ReportWarning("The evidence-gathering sub-workflow completed with errors; its last transcript message is used as the report.");
                    }
                    else if (transcript is null)
                    {
                        Reporter.ReportWarning("The evidence-gathering sub-workflow completed without errors but produced no final output; the report is empty.");
                    }

                    RunStatus status = await run.GetStatusAsync(ct).ConfigureAwait(false);
                    Reporter.ReportDebug($"[{Id}] Sub-run ended in status {status}.");

                    ChatMessage report = new(ChatRole.User, reportText);
                    return StepOutcome<ChatMessage>.Continue(report);
                }, "⚠️ The evidence-gathering run could not produce a report; the investigation stopped here.", cancellationToken)
                .ConfigureAwait(false);
    }
}
