// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         WorkflowEventProcessor.cs
// Author: Kyle L. Crowder
// Build Num:  121522



using System.Text;

using Microsoft.Agents.AI.Workflows.Specialized.Magentic;

using SentinelCore.Contracts.Abstractions;




namespace SentinelCore.Orchestrations.Services;





/// <summary>
///     Concrete implementation of IWorkflowEventProcessor.
///     Handles the formatting and reporting of all workflow events,
///     including streaming accumulation and flushing.
/// </summary>
public sealed class WorkflowEventProcessor : IWorkflowEventProcessor
{

    private readonly object _lock = new();
    private readonly Stack<StringBuilder> _pool = new();
    private readonly ISystemReporter _reporter;
    private readonly Dictionary<string, StringBuilder> _responseAccumulators = new(StringComparer.Ordinal);

    /// <summary>
    ///     The delimiter that marks the terminal report of a multi-agent group workflow, so the report stays
    ///     distinguishable from progress markers, plan-ledger blocks, and operator notices in the same stream.
    /// </summary>
    private const string GroupReportHeader = "========== GROUP WORKFLOW FINAL REPORT ==========";








    /// <summary>
    ///     Initializes a new instance of the <see cref="WorkflowEventProcessor" /> class.
    /// </summary>
    /// <param name="reporter">The reporter used for workflow event diagnostics and errors.</param>
    public WorkflowEventProcessor(ISystemReporter reporter)
    {
        _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
    }








    /// <summary>
    ///     Processes a single workflow event, handling formatting and reporting.
    /// </summary>
    /// <param name="evt">The workflow event to process.</param>
    /// <returns>
    ///     A string containing the formatted details of an intentionally yielded workflow output
    ///     event for UI display, or an empty string for all other events. Executor lifecycle and
    ///     agent response events are reported to loggers only and are never surfaced as UI chat
    ///     messages.
    /// </returns>
    public string ProcessEvent(WorkflowEvent evt)
    {
        // Validate the event
        if (evt is null)
        {
            throw new ArgumentNullException(nameof(evt));
        }

        try
        {
            // Buffer streaming update chunks; they are reported as part of the complete message.
            if (evt is AgentResponseUpdateEvent updateEvent)
            {
                string accumulatorKey = BuildAccumulatorKey(updateEvent.ExecutorId, updateEvent.Update.ResponseId, updateEvent.Update.MessageId);
                AccumulateUpdate(accumulatorKey, updateEvent.Update.Text);
                return string.Empty; // Don't clutter UI with "buffered" messages.
            }

            // Process event based on its type
            string? eventDetails = GetEventDetails(evt);

            if (eventDetails is null)
            {
                return string.Empty;
            }

            // Route error events to ReportError, warning-class events to ReportWarning, others to ReportInfo.
            if (evt is SubworkflowErrorEvent or ExecutorFailedEvent or WorkflowErrorEvent)
            {
                _reporter.ReportError(eventDetails, (evt as WorkflowErrorEvent)?.Exception ?? (evt as SubworkflowErrorEvent)?.Exception);
            }
            else if (evt is RequestInfoEvent or SubworkflowWarningEvent or WorkflowWarningEvent || IsRequestHaltEvent(evt))
            {
                // Halt requests, pending-input pauses, and warnings can end or stall a run without any
                // error event, so surface them at warning severity.
                _reporter.ReportWarning(eventDetails);
            }
            else
            {
                // WorkflowOutputEvent is reported like every other event here; only its formatted
                // text is additionally returned for UI display below.
                //_reporter.ReportInfo(eventDetails);
                Console.WriteLine(eventDetails);
                // Send all workflow output to the UI for display, even if it's not a WorkflowOutputEvent.
            }

            // Return formatted text for UI display ONLY for intentionally yielded workflow output.
            // Agent response and executor lifecycle events stay on the log/reporting channel above.
            if (evt is WorkflowOutputEvent)
            {
                return eventDetails;
            }

            return string.Empty;
        }
        catch (Exception ex)
        {
            // A throwing formatter must never take down the run; report the failure and continue with an
            // empty result so the event stream keeps flowing.
            _reporter.ReportError($"Failed to process workflow event '{evt.GetType().Name}': {ex.Message}", ex);
            return string.Empty;
        }
    }








    /// <summary>
    ///     Clears all accumulated streaming response chunks.
    /// </summary>
    public void ResetEventAccumulators()
    {
        lock (_lock)
        {
            foreach (StringBuilder sb in _responseAccumulators.Values)
            {
                ReturnStringBuilder(sb);
            }

            _responseAccumulators.Clear();
        }
    }








    // --- Private Helper Methods ---








    /// <summary>
    ///     Buffers a streamed response chunk under its response-stream key.
    /// </summary>
    /// <param name="accumulatorKey">Composite key that identifies a single response stream.</param>
    /// <param name="chunk">The streamed text chunk to append.</param>
    private void AccumulateUpdate(string accumulatorKey, string chunk)
    {
        lock (_lock)
        {
            if (!_responseAccumulators.TryGetValue(accumulatorKey, out StringBuilder? sb))
            {
                sb = GetStringBuilder();
                _responseAccumulators[accumulatorKey] = sb;
            }

            sb.Append(chunk);
        }
    }








    /// <summary>
    ///     Builds a stable stream key for buffering updates from the same executor response.
    /// </summary>
    /// <param name="executorId">The executor that emitted the update.</param>
    /// <param name="responseId">Optional provider response identifier.</param>
    /// <param name="messageId">Optional provider message identifier.</param>
    /// <returns>A composite key used by the response accumulator.</returns>
    private static string BuildAccumulatorKey(string executorId, string? responseId, string? messageId)
    {
        string streamId = !string.IsNullOrWhiteSpace(responseId) ? responseId : !string.IsNullOrWhiteSpace(messageId) ? messageId : executorId;

        return $"{executorId}:{streamId}";
    }








    /// <summary>
    ///     Extracts the terminal report a multi-agent group workflow yields, or <see langword="null" /> when the
    ///     event does not carry one.
    /// </summary>
    /// <param name="evt">The workflow output event to inspect.</param>
    /// <returns>The report text, or <see langword="null" /> when the output is not a group-workflow report.</returns>
    /// <remarks>
    ///     <para>
    ///         Two shapes carry a group-workflow report. Both are matched as an <see cref="IReadOnlyList{T}" /> of
    ///         <see cref="ChatMessage" /> and both arrive as a single untagged terminal
    ///         <see cref="WorkflowOutputEvent" />: the Magentic orchestrator's final answer - a single-element
    ///         list holding the manager-synthesized report, which <c>SubWorkflowExecutor</c> yields to the parent -
    ///         and other group workflows' conversation transcript, whose last text-bearing message is the team's answer.
    ///     </para>
    ///     <para>
    ///         Individual participant turns arrive as intermediate-tagged <see cref="AgentResponseUpdate" /> outputs
    ///         and are progress, not reports, so they are left to the generic formatting path.
    ///     </para>
    /// </remarks>
    private string? ExtractGroupReport(WorkflowOutputEvent evt)
    {
        if (evt.Data is not IReadOnlyList<ChatMessage> transcript)
        {
            return null;
        }

        _reporter.ReportDebug("\n\n=== Final Conversation Transcript ===\n");
        foreach (ChatMessage message in transcript)
        {
            _reporter.ReportDebug($"{message.AuthorName ?? message.Role.ToString()}: {message.Text}");
        }

        for (int index = transcript.Count - 1; index >= 0; index--)
        {
            string text = transcript[index].Text;
            if (!string.IsNullOrWhiteSpace(text))
            {
                return text;
            }
        }

        return string.Empty;
    }








    /// <summary>
    ///     Flushes all buffered chunks associated with the specified executor.
    /// </summary>
    /// <param name="executorId">The executor identifier whose buffered chunks should be flushed.</param>
    /// <returns>Concatenated buffered output for the executor, if any; otherwise an empty string.</returns>
    private string FlushAccumulatedResponsesForExecutor(string executorId)
    {
        List<string> keysToFlush;
        lock (_lock)
        {
            keysToFlush = _responseAccumulators.Keys.Where(key => key.StartsWith(executorId + ":", StringComparison.Ordinal)).ToList();
        }

        if (keysToFlush.Count == 0)
        {
            return string.Empty;
        }

        StringBuilder combined = GetStringBuilder();
        try
        {
            foreach (string key in keysToFlush)
            {
                StringBuilder? sb;
                lock (_lock)
                {
                    if (!_responseAccumulators.Remove(key, out sb))
                    {
                        continue;
                    }
                }

                if (combined.Length > 0)
                {
                    combined.AppendLine();
                }

                combined.Append(sb.ToString());
                ReturnStringBuilder(sb);
            }

            return combined.ToString();
        }
        finally
        {
            ReturnStringBuilder(combined);
        }
    }








    /// <summary>
    ///     Flushes all buffered chunks across all executors.
    /// </summary>
    /// <returns>Concatenated buffered output, if any; otherwise an empty string.</returns>
    private string FlushAllAccumulatedResponses()
    {
        List<string> keysToFlush;
        lock (_lock)
        {
            keysToFlush = _responseAccumulators.Keys.ToList();
        }

        if (keysToFlush.Count == 0)
        {
            return string.Empty;
        }

        StringBuilder combined = GetStringBuilder();
        try
        {
            foreach (string key in keysToFlush)
            {
                StringBuilder? sb;
                lock (_lock)
                {
                    if (!_responseAccumulators.Remove(key, out sb))
                    {
                        continue;
                    }
                }

                if (combined.Length > 0)
                {
                    combined.AppendLine();
                }

                combined.Append(sb.ToString());
                ReturnStringBuilder(sb);
            }

            return combined.ToString();
        }
        finally
        {
            ReturnStringBuilder(combined);
        }
    }








    /// <summary>
    ///     Formats a completed agent response and merges it with any buffered streamed chunks.
    /// </summary>
    /// <param name="evt">The completed agent response event.</param>
    /// <returns>Formatted response text for UI display, or null when no output exists.</returns>
    private string? FormatAgentResponseEvent(AgentResponseEvent evt)
    {
        string accumulated = FlushAccumulatedResponsesForExecutor(evt.ExecutorId);
        string text = evt.Response.Text;

        // Determine the most complete version of the output.
        string fullOutput;
        if (string.IsNullOrEmpty(accumulated))
        {
            fullOutput = text;
        }
        else if (string.IsNullOrEmpty(text))
        {
            fullOutput = accumulated;
        }
        else if (text.Contains(accumulated, StringComparison.Ordinal))
        {
            fullOutput = text;
        }
        else if (accumulated.Contains(text, StringComparison.Ordinal))
        {
            fullOutput = accumulated;
        }
        else
        {
            // Combine them if they aren't subsets.
            fullOutput = accumulated + text;
        }

        if (string.IsNullOrWhiteSpace(fullOutput))
        {
            return null;
        }

        return $"Agent {evt.ExecutorId} response: {fullOutput}";
    }








    private string? FormatExecutorCompletedEvent(ExecutorCompletedEvent evt)
    {
        string accumulated = FlushAccumulatedResponsesForExecutor(evt.ExecutorId);
        if (string.IsNullOrEmpty(accumulated))
        {
            return null; // Return null so it's not printed if no output was pending
        }

        return $"Agent {evt.ExecutorId} (completed): {accumulated}";
    }








    private string? FormatExecutorEvent(ExecutorEvent evt)
    {
        if (evt == null)
        {
            throw new ArgumentNullException(nameof(evt));
        }



        StringBuilder sb = GetStringBuilder();
        try
        {
            sb.AppendLine($"Executor Event: {evt.ExecutorId}");
            sb.AppendLine($"Timestamp: {evt.Data}");

            return sb.ToString();
        }
        finally
        {
            ReturnStringBuilder(sb);
        }
    }








    private string FormatExecutorFailedEvent(ExecutorFailedEvent evt)
    {
        // evt.Data may be null; guard against NRE.
        string message = evt.Data?.Message ?? "(no error message)";
        return $"Executor failed: {evt.ExecutorId}, Error: {message}";
    }








    private string FormatExecutorInvokedEvent(ExecutorInvokedEvent evt)
    {
        return $"Executor invoked: {evt.ExecutorId}";
    }








    private string? FormatMagenticPlanCreatedEvent(MagenticPlanCreatedEvent evt)
    {
        if (evt == null)
        {
            throw new ArgumentNullException(nameof(evt));
        }

        StringBuilder sb = GetStringBuilder();
        try
        {

            sb.AppendLine("Magentic Plan Created Event:");
            sb.AppendLine($"Details: {evt.FullTaskLedger}");
            sb.AppendLine($"Created By: {evt.Data}");

            return sb.ToString();
        }
        finally
        {
            ReturnStringBuilder(sb);
        }
    }








    private string? FormatOrchestratorEvent(MagenticOrchestratorEvent evt)
    {
        if (evt == null)
        {
            throw new ArgumentNullException(nameof(evt));
        }

        return $"Orchestrator Event: {evt.Data}";
    }








    private string? FormatProgressLedger(MagenticProgressLedgerUpdatedEvent magenticProgressLedgerUpdatedEvent)
    {
        if (magenticProgressLedgerUpdatedEvent == null)
        {
            throw new ArgumentNullException(nameof(magenticProgressLedgerUpdatedEvent));
        }

        StringBuilder stringBuilder = GetStringBuilder();
        try
        {
            stringBuilder.AppendLine("Progress Ledger Updated:");
            stringBuilder.AppendLine($"Timestamp: {magenticProgressLedgerUpdatedEvent.ProgressLedger}");
            stringBuilder.AppendLine($"Executor ID: {magenticProgressLedgerUpdatedEvent.Data}");

            return stringBuilder.ToString();
        }
        finally
        {
            ReturnStringBuilder(stringBuilder);
        }
    }








    private string FormatProgressMarkerEvent(WorkflowEvent progressMarker)
    {
        return $"Executor progress: {progressMarker.Data}";
    }








    private string? FormatReplannedEvent(MagenticReplannedEvent evt)
    {
        if (evt == null)
        {
            throw new ArgumentNullException(nameof(evt));
        }

        StringBuilder stringBuilder = GetStringBuilder();
        try
        {
            stringBuilder.AppendLine("Magentic Replanned Event:");
            stringBuilder.AppendLine($"- Plan ID: {evt.FullTaskLedger}");
            stringBuilder.AppendLine($"- Timestamp: {evt.Data}");
            stringBuilder.AppendLine($"- Reason: {evt.ToString()}");

            return stringBuilder.ToString();
        }
        finally
        {
            ReturnStringBuilder(stringBuilder);
        }
    }








    private string FormatRequestHaltEvent(WorkflowEvent requestHalt)
    {
        StringBuilder stringBuilder = GetStringBuilder();
        try
        {
            stringBuilder.AppendLine("Workflow halt requested: an executor asked the run to halt, so no further processing will occur and the event stream will now end.");

            if (requestHalt.Data is not null)
            {
                stringBuilder.AppendLine($"Halt context: {requestHalt.Data}");
            }

            return stringBuilder.ToString();
        }
        finally
        {
            ReturnStringBuilder(stringBuilder);
        }
    }








    private string FormatRequestInfoEvent(RequestInfoEvent evt)
    {
        return $"Workflow paused waiting for external input: request '{evt.Request.RequestId}' (data: {evt.Request.Data}) is unanswered. The run stays pending until a response is sent via SendResponsesAsync; if none is sent, the run may end without output.";
    }








    private string FormatSubWorkflowErrorEvent(SubworkflowErrorEvent subworkflowError)
    {
        // No meaningful error string is currently available; return an empty string to avoid null.
        return $"SubWorkflow error: {subworkflowError.SubworkflowId}, Error: {subworkflowError.Data}";
    }








    private string FormatSubworkflowWarningEvent(SubworkflowWarningEvent subworkflowWarning)
    {
        return $"Subworkflow warning: {subworkflowWarning.SubWorkflowId}, {subworkflowWarning.Data}";
    }








    private string FormatSuperStepCompletedEvent(SuperStepCompletedEvent evt)
    {
        SuperStepCompletionInfo? completionInfo = evt.CompletionInfo;

        if (completionInfo is null)
        {
            return $"SuperStep {evt.StepNumber} completed: no completion info available.";
        }

        if (completionInfo.HasPendingRequests || completionInfo.HasPendingMessages)
        {
            // Unresolved pending work means the run cannot complete until it is answered or drained;
            // this is a common silent-stall shape, so surface it at warning severity.
            _reporter.ReportWarning($"SuperStep {evt.StepNumber} completed: pendingRequests={completionInfo.HasPendingRequests}, pendingMessages={completionInfo.HasPendingMessages}.");
        }

        return $"SuperStep {evt.StepNumber} completed: activated=[{string.Join(", ", completionInfo.ActivatedExecutors)}] instantiated=[{string.Join(", ", completionInfo.InstantiatedExecutors)}] stateUpdated={completionInfo.StateUpdated} pendingMessages={completionInfo.HasPendingMessages} pendingRequests={completionInfo.HasPendingRequests}";
    }








    private string? FormatSuperStepEvent(SuperStepEvent superStepEvent)
    {
        if (superStepEvent == null)
        {
            throw new ArgumentNullException(nameof(superStepEvent));
        }

        StringBuilder stringBuilder = GetStringBuilder();
        try
        {
            stringBuilder.AppendLine($"SuperStep Event StepNum: {superStepEvent.StepNumber}");
            stringBuilder.AppendLine($"Data: {superStepEvent.Data}");
            stringBuilder.AppendLine($"Details: {superStepEvent.ToString()}");

            return stringBuilder.ToString();
        }
        finally
        {
            ReturnStringBuilder(stringBuilder);
        }
    }








    private string FormatSuperStepStartedEvent(SuperStepStartedEvent evt)
    {
        return $"Superstep started: {evt.StepNumber}";
    }








    private string FormatWorkflowErrorEvent(WorkflowErrorEvent evt)
    {
        // evt.Exception may be null; provide a fallback message.
        string msg = evt.Exception?.Message ?? "(no exception message)";
        return $"Workflow error: {msg}";
    }








    /// <summary>
    ///     Formats operator-facing workflow output and appends any buffered streamed chunks that were not emitted by
    ///     terminal agent events.
    /// </summary>
    /// <param name="evt">The workflow output event.</param>
    /// <returns>
    ///     Formatted output text for UI display, or <see langword="null" /> when the output is internal routing traffic.
    /// </returns>
    private string? FormatWorkflowOutputEvent(WorkflowOutputEvent evt)
    {
        // MAF's typed executors auto-yield their handler's return value, so a routing executor's forwarded
        // inbound message (role User) is emitted as workflow output alongside any notice it yields. That is
        // internal routing traffic, not operator-facing content, so it is projected out here; assistant and
        // system notices, and group reports, still reach the UI.
        if (evt.Data is ChatMessage message && message.Role == ChatRole.User)
        {
            return null;
        }

        string? groupReport = ExtractGroupReport(evt);

        string formatted = groupReport is null ? $"Workflow output: {evt.Data}" : $"{GroupReportHeader}{Environment.NewLine}{groupReport}{Environment.NewLine}{new string('=', GroupReportHeader.Length)}";

        string residualBufferedOutput = FlushAllAccumulatedResponses();
        if (string.IsNullOrWhiteSpace(residualBufferedOutput))
        {
            return formatted;
        }

        return $"{formatted}{Environment.NewLine}{residualBufferedOutput}";
    }








    private string FormatWorkflowStartedEvent(WorkflowStartedEvent evt)
    {
        return $"Workflow started: {evt.Data}";
    }








    private string FormatWorkflowWarningEvent(WorkflowWarningEvent evt)
    {
        return $"Workflow warning: {evt.Data}";
    }








    private string? GetEventDetails(WorkflowEvent evt)
    {
        // MAF keeps RequestHaltEvent internal to its assembly, so the public WorkflowEvent instance is
        // matched by type name rather than by a type pattern.
        if (IsRequestHaltEvent(evt))
        {
            return FormatRequestHaltEvent(evt);
        }

        // A plain (non-derived) WorkflowEvent instance is an executor progress marker emitted through
        // IWorkflowContext.AddEventAsync; the exact-type match keeps all derived event types on the switch.
        if (evt.GetType() == typeof(WorkflowEvent))
        {
            return FormatProgressMarkerEvent(evt);
        }

        return evt switch
        {
                WorkflowStartedEvent startedEvent => FormatWorkflowStartedEvent(startedEvent),
                AgentResponseEvent responseEvent => FormatAgentResponseEvent(responseEvent),
                AgentResponseUpdateEvent => null, // buffered; flushed on AgentResponseEvent or ExecutorCompletedEvent
                SubworkflowErrorEvent subworkflowError => FormatSubWorkflowErrorEvent(subworkflowError),
                SubworkflowWarningEvent subworkflowWarningEvent => FormatSubworkflowWarningEvent(subworkflowWarningEvent),

                ExecutorCompletedEvent completedEvent => FormatExecutorCompletedEvent(completedEvent),
                WorkflowOutputEvent outputEvent => FormatWorkflowOutputEvent(outputEvent),
                WorkflowErrorEvent errorEvent => FormatWorkflowErrorEvent(errorEvent),
                ExecutorFailedEvent failedEvent => FormatExecutorFailedEvent(failedEvent),
                WorkflowWarningEvent warningEvent => FormatWorkflowWarningEvent(warningEvent),
                ExecutorInvokedEvent invokedEvent => FormatExecutorInvokedEvent(invokedEvent),
                SuperStepCompletedEvent superStepCompletedEvent => FormatSuperStepCompletedEvent(superStepCompletedEvent),
                SuperStepStartedEvent superStepStartedEvent => FormatSuperStepStartedEvent(superStepStartedEvent),
                RequestInfoEvent requestInfoEvent => FormatRequestInfoEvent(requestInfoEvent),
                MagenticPlanCreatedEvent magenticPlanCreatedEvent => FormatMagenticPlanCreatedEvent(magenticPlanCreatedEvent),
                SuperStepEvent superStepEvent => FormatSuperStepEvent(superStepEvent),
                ExecutorEvent executorEvent => FormatExecutorEvent(executorEvent),
                MagenticProgressLedgerUpdatedEvent magenticProgressLedgerUpdatedEvent => FormatProgressLedger(magenticProgressLedgerUpdatedEvent),
                MagenticReplannedEvent magenticReplannedEvent => FormatReplannedEvent(magenticReplannedEvent),
                MagenticOrchestratorEvent magenticOrchestratorEvent => FormatOrchestratorEvent(magenticOrchestratorEvent),
                _ => $"Unknown event type: {evt.GetType().Name}"
        };
    }








    private StringBuilder GetStringBuilder()
    {
        lock (_lock)
        {
            return _pool.Count > 0 ? _pool.Pop() : new();
        }
    }








    /// <summary>
    ///     Determines whether the event is a halt request. MAF keeps <c>RequestHaltEvent</c> internal to its
    ///     assembly, so the public <see cref="WorkflowEvent" /> instance is matched by type name instead.
    /// </summary>
    private static bool IsRequestHaltEvent(WorkflowEvent evt)
    {
        return string.Equals(evt.GetType().Name, "RequestHaltEvent", StringComparison.Ordinal);
    }








    private void ReturnStringBuilder(StringBuilder sb)
    {
        sb.Clear();
        lock (_lock)
        {
            _pool.Push(sb);
        }
    }
}
