// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         WorkflowEventTraceRenderer.cs
// Author: Kyle L. Crowder
// Build Num:  121702



using System.Text;

using Microsoft.Agents.AI.Workflows.Specialized.Magentic;

using SentinelCore.CaseFlowEngine.Infrastructure;




namespace SentinelCore.Orchestrations.Services;





public sealed class WorkflowEventTraceRenderer
{

    /// <summary>The intermediate messages accumulated while rendering, keyed by response stream.</summary>
    private readonly Dictionary<string, (string Agent, StringBuilder Text)> _intermediate = new(StringComparer.Ordinal);



    private const string SectionSeparator = "============================================================";
    private const bool ShowAgentMessages = true;

    // Trace switches: agent messages and tool traffic are the independent sections a trace can carry. They stay
    // named so a trace level can gate them later without touching the rendering. An event type the switch does
    // not know is always rendered, so no event can pass silently.
    private const bool ShowToolCalls = true;
    private const bool ShowToolResults = true;








    /// <summary>
    ///     Initializes a new renderer; both capture flags default to off.
    /// </summary>
    /// <param name="captureIntermediate">
    ///     When <see langword="true" />, intermediate group-orchestration messages are
    ///     accumulated under <see cref="IntermediateMessages" />.
    /// </param>
    /// <param name="captureFinal">
    ///     When <see langword="true" />, the final group report is accumulated under
    ///     <see cref="FinalReport" />.
    /// </param>
    public WorkflowEventTraceRenderer(bool captureIntermediate = false, bool captureFinal = false)
    {
        CaptureIntermediate = captureIntermediate;
        CaptureFinal = captureFinal;
    }








    /// <summary>
    ///     When <see langword="true" />, the final report the group's manager produced at completion is accumulated
    ///     under <see cref="FinalReport" /> for use when the run ends.
    /// </summary>
    public bool CaptureFinal { get; set; }



    /// <summary>
    ///     When <see langword="true" />, the intermediate messages the group orchestration yields — its participant
    ///     turns — are accumulated under <see cref="IntermediateMessages" /> for use when the run ends.
    /// </summary>
    public bool CaptureIntermediate { get; set; }



    /// <summary>
    ///     The final report the group's manager produced at completion, or <see langword="null" /> before a
    ///     terminal transcript was rendered; the most recent terminal transcript wins.
    /// </summary>
    public string? FinalReport { get; private set; }



    /// <summary>
    ///     The intermediate messages accumulated while rendering; empty until the run yields its first turn.
    /// </summary>
    /// <remarks>
    ///     A turn streams, so a turn's text is the concatenation the renderer received for its response stream;
    ///     turns without stream identifiers arrive one entry per event.
    /// </remarks>
    public IReadOnlyList<IntermediateMessage> IntermediateMessages
    {
        get
        {
            List<IntermediateMessage> messages = new(_intermediate.Count);

            foreach ((string Agent, StringBuilder Text) entry in _intermediate.Values)
            {
                if (entry.Text.Length > 0)
                {
                    messages.Add(new IntermediateMessage(entry.Agent, entry.Text.ToString()));
                }
            }

            return messages;
        }
    }








    /// <summary>
    ///     Appends the final response of an agent, then the contents of every message it carries.
    /// </summary>
    /// <param name="trace">The trace being built.</param>
    /// <param name="response">The final agent response to append.</param>
    private static void AppendAgentResponse(StringBuilder trace, AgentResponse response)
    {
        string agent = GetAgentName(response.AgentId);

        string text = ExtractAgentResponseText(response);

        if (ShowAgentMessages && !string.IsNullOrWhiteSpace(text))
        {
            trace.AppendLine();
            trace.AppendLine(SectionSeparator);
            trace.AppendLine($"FINAL RESPONSE : {agent}");
            trace.AppendLine(SectionSeparator);
            trace.AppendLine(text);
            trace.AppendLine();
        }

        if (response.Messages is not null)
        {
            foreach (ChatMessage msg in response.Messages)
            {
                AppendContents(trace, GetSpeaker(msg), msg.Contents);
            }
        }
    }








    /// <summary>
    ///     Appends a chat message: its text under the speaker's name, then its tool traffic and non-text content.
    /// </summary>
    /// <param name="trace">The trace being built.</param>
    /// <param name="message">The message to append.</param>
    private static void AppendChatMessage(StringBuilder trace, ChatMessage message)
    {
        string speaker = GetSpeaker(message);

        string text = GetMessageText(message);

        if (ShowAgentMessages && !string.IsNullOrWhiteSpace(text))
        {
            trace.AppendLine($"[{speaker}]");
            trace.AppendLine(text);
            trace.AppendLine();
        }

        if (ShowToolCalls || ShowToolResults)
        {
            AppendContents(trace, speaker, message.Contents);
        }
    }








    /// <summary>
    ///     Appends the text, reasoning, tool, usage, and non-text content of agent contents.
    /// </summary>
    /// <param name="trace">The trace being built.</param>
    /// <param name="agent">The name of the agent that produced the contents.</param>
    /// <param name="contents">The contents to append, if any.</param>
    private static void AppendContents(StringBuilder trace, string agent, IEnumerable<AIContent>? contents)
    {
        if (contents is null)
        {
            return;
        }

        foreach (AIContent content in contents)
        {
            switch (content)
            {
                case TextContent text:
                {
                    if (!string.IsNullOrWhiteSpace(text.Text))
                    {
                        trace.AppendLine($"[{agent}]");
                        trace.AppendLine(text.Text);
                        trace.AppendLine();
                    }

                    break;
                }

                case TextReasoningContent reasoning:
                {
                    if (!string.IsNullOrWhiteSpace(reasoning.Text))
                    {
                        trace.AppendLine($"[{agent}] [reasoning]");
                        trace.AppendLine(reasoning.Text);
                        trace.AppendLine();
                    }

                    break;
                }

                case FunctionCallContent functionCall:
                {
                    trace.AppendLine($"[{agent}] [tool-call] " + $"{functionCall.Name}({functionCall.Arguments})");
                    trace.AppendLine();
                    break;
                }

                case FunctionResultContent functionResult:
                {
                    trace.AppendLine($"[{agent}] [tool-result] " + $"{functionResult.CallId} -> {functionResult.Result}");
                    trace.AppendLine();
                    break;
                }

                case UsageContent usage:
                {
                    trace.AppendLine($"[{agent}] [usage] " + $"Input={usage.Details?.InputTokenCount ?? 0}, " + $"Output={usage.Details?.OutputTokenCount ?? 0}");
                    break;
                }

                case DataContent data:
                {
                    trace.AppendLine($"[{agent}] [data] {data.MediaType}");
                    break;
                }

                case UriContent uri:
                {
                    trace.AppendLine($"[{agent}] [uri] {uri.Uri}");
                    break;
                }

                default:
                {
                    trace.AppendLine($"[{agent}] [content:{content.GetType().Name}]");
                    trace.AppendLine(content.ToString());
                    break;
                }
            }
        }
    }








    /// <summary>
    ///     Appends the internal halt request MAF emits to end a run.
    /// </summary>
    /// <param name="trace">The trace being built.</param>
    /// <param name="requestHalt">The halt-request event.</param>
    private static void AppendHalt(StringBuilder trace, WorkflowEvent requestHalt)
    {
        trace.AppendLine("[HALT REQUESTED] an executor asked the run to halt, so no further processing will occur and the event stream will now end.");

        if (requestHalt.Data is not null)
        {
            trace.AppendLine($"Halt context: {requestHalt.Data}");
        }
    }








    /// <summary>
    ///     Appends the buffered response text collected from streamed updates.
    /// </summary>
    /// <param name="trace">The trace being built.</param>
    /// <param name="responseBuffers">The buffered text, keyed by response stream.</param>
    private static void AppendRehydratedResponses(StringBuilder trace, Dictionary<string, (string Agent, StringBuilder Text)> responseBuffers)
    {
        if (responseBuffers.Count == 0)
        {
            return;
        }

        trace.AppendLine();
        trace.AppendLine(SectionSeparator);
        trace.AppendLine("REHYDRATED AGENT RESPONSES");
        trace.AppendLine(SectionSeparator);
        trace.AppendLine();

        foreach ((string Agent, StringBuilder Text) response in responseBuffers.Values)
        {
            if (response.Text.Length == 0)
            {
                continue;
            }

            trace.AppendLine($"[{response.Agent}]");
            trace.AppendLine(response.Text.ToString());
            trace.AppendLine();
        }
    }








    /// <summary>
    ///     Appends the completion details of a super step, including unresolved pending work, which is a common
    ///     silent-stall shape.
    /// </summary>
    /// <param name="trace">The trace being built.</param>
    /// <param name="superStepCompletedEvent">The completed super step.</param>
    private static void AppendSuperStepCompletion(StringBuilder trace, SuperStepCompletedEvent superStepCompletedEvent)
    {
        SuperStepCompletionInfo? completionInfo = superStepCompletedEvent.CompletionInfo;

        if (completionInfo is null)
        {
            trace.AppendLine($"[SUPER STEP {superStepCompletedEvent.StepNumber} COMPLETED] no completion info available.");
            return;
        }

        trace.AppendLine($"[SUPER STEP {superStepCompletedEvent.StepNumber} COMPLETED] activated=[{string.Join(", ", completionInfo.ActivatedExecutors)}] instantiated=[{string.Join(", ", completionInfo.InstantiatedExecutors)}] stateUpdated={completionInfo.StateUpdated} pendingMessages={completionInfo.HasPendingMessages} pendingRequests={completionInfo.HasPendingRequests}");
    }








    /// <summary>
    ///     Buffers streamed update text under its response-stream key.
    /// </summary>
    /// <param name="responseBuffers">The buffered text, keyed by response stream.</param>
    /// <param name="responseId">The response-stream identifier.</param>
    /// <param name="agent">The agent that produced the update.</param>
    /// <param name="text">The update text, if any.</param>
    private static void AppendUpdateText(Dictionary<string, (string Agent, StringBuilder Text)> responseBuffers, string responseId, string agent, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        if (!responseBuffers.TryGetValue(responseId, out (string Agent, StringBuilder Text) entry))
        {
            entry = (agent, new());
            responseBuffers[responseId] = entry;
        }

        entry.Text.Append(text);
    }








    /// <summary>
    ///     Records the group report carried by a terminal chat-message transcript: the last text-bearing message
    ///     the manager's group produced. Later transcripts replace an earlier report, as only the terminal one
    ///     matters when the run ends.
    /// </summary>
    /// <param name="transcript">The transcript the terminal output carried.</param>
    private void CaptureFinalReport(IReadOnlyList<ChatMessage> transcript)
    {
        if (!CaptureFinal)
        {
            return;
        }

        for (int index = transcript.Count - 1; index >= 0; index--)
        {
            if (!string.IsNullOrWhiteSpace(transcript[index].Text))
            {
                FinalReport = transcript[index].Text;
                return;
            }
        }
    }








    /// <summary>
    ///     Accumulates one intermediate message under its response-stream key when <see cref="CaptureIntermediate" />
    ///     is set. Updates that carry a response- or message-identifier merge into one message per stream; every
    ///     other message arrives under its own key, so unkeyed streams show one entry per event.
    /// </summary>
    /// <param name="streamId">The response- or message-identifier of the stream, if the message carries one.</param>
    /// <param name="agent">The agent that produced the message.</param>
    /// <param name="text">The message text to accumulate.</param>
    private void CaptureIntermediateText(string? streamId, string agent, string? text)
    {
        if (!CaptureIntermediate || string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        string key = string.IsNullOrWhiteSpace(streamId) ? Guid.NewGuid().ToString("N") : streamId;

        if (!_intermediate.TryGetValue(key, out (string Agent, StringBuilder Text) entry))
        {
            entry = (agent, new());
            _intermediate[key] = entry;
        }

        entry.Text.Append(text);
    }








    /// <summary>
    ///     Renders event data, or <c>(none)</c> when the data is absent, so every detail line accounts for its value.
    /// </summary>
    /// <param name="data">The event data.</param>
    /// <returns>The data text, or <c>(none)</c>.</returns>
    private static string DataOrNone(object? data)
    {
        return data?.ToString() ?? "(none)";
    }








    /// <summary>
    ///     Extracts the text an agent response carries: its text when present, otherwise the text contents of
    ///     every message it holds.
    /// </summary>
    /// <param name="response">The response to read.</param>
    /// <returns>The response text, or an empty string.</returns>
    private static string ExtractAgentResponseText(AgentResponse response)
    {
        return !string.IsNullOrWhiteSpace(response.Text) ? response.Text : string.Join(Environment.NewLine, response.Messages?.SelectMany(m => m.Contents).OfType<TextContent>().Select(t => t.Text) ?? Enumerable.Empty<string>());
    }








    /// <summary>
    ///     Extracts the text carried by contents, including the reasoning chunks that streaming updates carry
    ///     alongside their text.
    /// </summary>
    /// <param name="contents">The contents to read, if any.</param>
    /// <returns>The concatenated text, or an empty string.</returns>
    private static string ExtractTextFromContents(IEnumerable<AIContent>? contents)
    {
        if (contents is null)
        {
            return string.Empty;
        }

        StringBuilder builder = new();

        foreach (AIContent content in contents)
        {
            switch (content)
            {
                case TextContent textContent:
                    builder.Append(textContent.Text);
                    break;

                // Streaming updates carry reasoning chunks as their own content type, so they are collected
                // alongside text instead of being dropped when update.Text is empty.
                case TextReasoningContent reasoningContent:
                    builder.Append(reasoningContent.Text);
                    break;
            }
        }

        return builder.ToString();
    }








    /// <summary>
    ///     Formats a Magentic progress ledger as a readable multi-line summary.
    /// </summary>
    /// <param name="ledger">The progress ledger to format.</param>
    /// <returns>The formatted ledger.</returns>
    private static string FormatProgressLedger(MagenticProgressLedger ledger)
    {
        Throw.IfNull(ledger);

        return string.Join(Environment.NewLine, $"Request satisfied: {ledger.IsRequestSatisfied}", $"In loop: {ledger.IsInLoop}", $"Making progress: {ledger.IsProgressBeingMade}", $"Next speaker: {ledger.NextSpeaker}", $"Instruction: {ledger.InstructionOrQuestion}");
    }








    /// <summary>
    ///     Resolves the display name of an agent identifier.
    /// </summary>
    /// <param name="agentId">The agent identifier, if any.</param>
    /// <returns>The agent identifier, or <c>Agent</c> when it is missing.</returns>
    private static string GetAgentName(string? agentId)
    {
        return string.IsNullOrWhiteSpace(agentId) ? "Agent" : agentId;
    }








    /// <summary>
    ///     Extracts the text a chat message carries: its text when present, otherwise the text and reasoning
    ///     contents it holds.
    /// </summary>
    /// <param name="message">The message to read.</param>
    /// <returns>The message text, or an empty string.</returns>
    private static string GetMessageText(ChatMessage message)
    {
        return !string.IsNullOrWhiteSpace(message.Text) ? message.Text : ExtractTextFromContents(message.Contents);
    }








    /// <summary>
    ///     Resolves the speaker of a chat message.
    /// </summary>
    /// <param name="message">The message to inspect.</param>
    /// <returns>The author name, the role, or <c>Unknown</c>.</returns>
    private static string GetSpeaker(ChatMessage message)
    {
        return message.AuthorName ?? message.Role.Value ?? "Unknown";
    }








    /// <summary>
    ///     Renders a single workflow event as a complete trace block.
    /// </summary>
    /// <param name="evt">The workflow event to render.</param>
    /// <returns>
    ///     The rendered trace text, including its section banners and any agent response text rehydrated from
    ///     streamed updates carried by the same event.
    /// </returns>
    /// <remarks>
    ///     Every event is accounted for. The derived-type switch covers every public MAF event type, the
    ///     MAF-internal halt request is matched by resolved type before the switch, a bare
    ///     <see cref="WorkflowEvent" /> is an executor progress marker, and the default case labels any other event
    ///     type as unhandled instead of dropping it.
    /// </remarks>
    public string Render(WorkflowEvent evt)
    {
        Throw.IfNull(evt);

        Dictionary<string, (string Agent, StringBuilder Text)> responseBuffers = new(StringComparer.Ordinal);
        StringBuilder trace = new();

        trace.AppendLine();
        trace.AppendLine(SectionSeparator);
        trace.AppendLine("WORKFLOW TRACE");
        trace.AppendLine(SectionSeparator);
        trace.AppendLine();




        // MAF keeps RequestHaltEvent internal to its assembly, so it is matched by resolved type (with a type-name
        // fallback) before the public event-type switch; a bare WorkflowEvent is the executor progress marker.
        if (WorkflowEventTypes.IsRequestHaltEvent(evt))
        {
            AppendHalt(trace, evt);
        }
        else if (evt.GetType() == typeof(WorkflowEvent))
        {
            trace.AppendLine($"[PROGRESS MARKER] {DataOrNone(evt.Data)}");
        }
        else
        {
            switch (evt)
            {
                //------------------------------------------------------------------
                // RUN LIFECYCLE AND DIAGNOSTICS
                //------------------------------------------------------------------
                case WorkflowStartedEvent startedEvent:
                {
                    trace.AppendLine($"[WORKFLOW STARTED] {DataOrNone(startedEvent.Data)}");
                    break;
                }

                case SubworkflowErrorEvent subworkflowError:
                {
                    trace.AppendLine($"[SUBWORKFLOW ERROR] {subworkflowError.SubworkflowId}, Error: {DataOrNone(subworkflowError.Data)}");
                    break;
                }

                case WorkflowErrorEvent errorEvent:
                {
                    trace.AppendLine($"[WORKFLOW ERROR] {errorEvent.Exception?.Message ?? DataOrNone(errorEvent.Data)}");
                    break;
                }

                case SubworkflowWarningEvent subworkflowWarningEvent:
                {
                    trace.AppendLine($"[SUBWORKFLOW WARNING] {subworkflowWarningEvent.SubWorkflowId}, {DataOrNone(subworkflowWarningEvent.Data)}");
                    break;
                }

                case WorkflowWarningEvent warningEvent:
                {
                    trace.AppendLine($"[WORKFLOW WARNING] {DataOrNone(warningEvent.Data)}");
                    break;
                }

                case RequestInfoEvent requestInfoEvent:
                {
                    trace.AppendLine($"[PENDING INPUT] request '{requestInfoEvent.Request.RequestId}' (data: {DataOrNone(requestInfoEvent.Request.Data)}) is unanswered; the run stays pending until a response is sent via SendResponsesAsync.");
                    break;
                }

                case SuperStepCompletedEvent superStepCompletedEvent:
                {
                    AppendSuperStepCompletion(trace, superStepCompletedEvent);
                    break;
                }

                case SuperStepStartedEvent superStepStartedEvent:
                {
                    trace.AppendLine($"[SUPER STEP {superStepStartedEvent.StepNumber} STARTED] {DataOrNone(superStepStartedEvent.Data)}");
                    break;
                }

                case SuperStepEvent superStepEvent:
                {
                    trace.AppendLine($"[SUPER STEP {superStepEvent.StepNumber}] {DataOrNone(superStepEvent.Data)}");
                    break;
                }

                //------------------------------------------------------------------
                // EXECUTOR LIFECYCLE
                //------------------------------------------------------------------
                case ExecutorInvokedEvent executorInvokedEvent:
                {
                    trace.AppendLine($"[EXECUTOR INVOKED] {executorInvokedEvent.ExecutorId}");
                    break;
                }

                case ExecutorCompletedEvent executorCompleted:
                {
                    trace.AppendLine($"[EXECUTOR COMPLETED] {executorCompleted.ExecutorId} {DataOrNone(executorCompleted.Data)}");
                    break;
                }

                case ExecutorFailedEvent executorFailedEvent:
                {
                    string message = executorFailedEvent.Data is Exception exception ? exception.Message : DataOrNone(executorFailedEvent.Data);
                    trace.AppendLine($"[EXECUTOR FAILED] {executorFailedEvent.ExecutorId}, Error: {message}");
                    break;
                }

                case ExecutorEvent executorEvent:
                {
                    trace.AppendLine($"[EXECUTOR EVENT] {executorEvent.ExecutorId} {DataOrNone(executorEvent.Data)}");
                    break;
                }

                //------------------------------------------------------------------
                // AGENT TRAFFIC
                //------------------------------------------------------------------
                case AgentResponseEvent agentResponseEvent:
                {
                    // Used to display the final response from managers of group chat orchestrations, which may
                    // include a summary of the investigation or a final decision.
                    AppendAgentResponse(trace, agentResponseEvent.Response);

                    if (agentResponseEvent.HasTag(OutputTag.Intermediate))
                    {
                        CaptureIntermediateText(null, GetAgentName(agentResponseEvent.Response.AgentId), ExtractAgentResponseText(agentResponseEvent.Response));
                    }

                    break;
                }

                case AgentResponseUpdateEvent agentResponseUpdateEvent:
                {
                    RenderAgentResponseUpdate(trace, responseBuffers, agentResponseUpdateEvent.Update, agentResponseUpdateEvent.ExecutorId, agentResponseUpdateEvent.HasTag(OutputTag.Intermediate));
                    break;
                }

                //------------------------------------------------------------------
                // OPERATOR-FACING OUTPUT
                //------------------------------------------------------------------
                case WorkflowOutputEvent outputEvent:
                {
                    RenderOutputEvent(trace, responseBuffers, outputEvent);
                    break;
                }

                //------------------------------------------------------------------
                // MAGENTIC ORCHESTRATOR
                //------------------------------------------------------------------
                case MagenticProgressLedgerUpdatedEvent progressLedgerUpdatedEvent:
                {
                    string ledger = progressLedgerUpdatedEvent.ProgressLedger is null ? "(no progress ledger available)" : FormatProgressLedger(progressLedgerUpdatedEvent.ProgressLedger);

                    trace.Append(RenderMagenticMessage("Progress Ledger", $"{ledger}{Environment.NewLine}Executor: {DataOrNone(progressLedgerUpdatedEvent.Data)}"));
                    break;
                }

                case MagenticPlanCreatedEvent planCreatedEvent:
                {
                    trace.Append(RenderMagenticMessage("Plan Created", $"Created by: {DataOrNone(planCreatedEvent.Data)}{Environment.NewLine}Task ledger: {planCreatedEvent.FullTaskLedger}"));
                    break;
                }

                case MagenticReplannedEvent replannedEvent:
                {
                    trace.Append(RenderMagenticMessage("Replanned", $"Task ledger: {replannedEvent.FullTaskLedger}{Environment.NewLine}Details: {DataOrNone(replannedEvent.Data)}"));
                    break;
                }

                case MagenticOrchestratorEvent orchestratorEvent:
                {
                    trace.AppendLine("[MAGENTIC ORCHESTRATOR]");
                    RenderPayload(trace, responseBuffers, orchestratorEvent.Data, $"Orchestrator: {DataOrNone(orchestratorEvent.Data)}");
                    break;
                }

                //------------------------------------------------------------------
                // UNKNOWN EVENT TYPE
                //------------------------------------------------------------------
                default:
                {
                    // A newly introduced MAF event type must not pass silently: the event is labelled and its
                    // payload is still traced through the payload switch.
                    trace.AppendLine($"[UNHANDLED EVENT TYPE: {evt.GetType().FullName ?? "<null>"}]");
                    RenderPayload(trace, responseBuffers, evt.Data, string.Empty);
                    break;
                }
            }
        }




        AppendRehydratedResponses(trace, responseBuffers);

        trace.AppendLine();
        trace.AppendLine(SectionSeparator);
        trace.AppendLine("END OF RUN");
        trace.AppendLine(SectionSeparator);

        return trace.ToString();
    }








    /// <summary>
    ///     Renders a streamed agent update: buffered for the rehydrated-responses section, captured as an
    ///     intermediate message when its event is intermediate-tagged, then its tool traffic and non-text contents.
    /// </summary>
    /// <param name="trace">The trace being built.</param>
    /// <param name="responseBuffers">The buffered text, keyed by response stream.</param>
    /// <param name="update">The streamed update to render.</param>
    /// <param name="executorId">The executor identifier backing the stream, for the stream key when the update carries none.</param>
    /// <param name="isIntermediate">Whether the event carrying the update is intermediate-tagged.</param>
    private void RenderAgentResponseUpdate(StringBuilder trace, Dictionary<string, (string Agent, StringBuilder Text)> responseBuffers, AgentResponseUpdate update, string? executorId, bool isIntermediate)
    {
        string agent = GetAgentName(update.AgentId);

        string updateText = !string.IsNullOrWhiteSpace(update.Text) ? update.Text : ExtractTextFromContents(update.Contents);

        string responseKey = !string.IsNullOrWhiteSpace(update.ResponseId) ? update.ResponseId : !string.IsNullOrWhiteSpace(update.MessageId) ? update.MessageId : !string.IsNullOrWhiteSpace(executorId) ? executorId : $"agent:{agent}";

        trace.AppendLine($"[AGENT RESPONSE UPDATE] {agent}");

        AppendUpdateText(responseBuffers, responseKey, agent, updateText);

        if (isIntermediate)
        {
            CaptureIntermediateText(responseKey, agent, updateText);
        }

        if (ShowToolCalls || ShowToolResults)
        {
            AppendContents(trace, agent, update.Contents);
        }
    }








    /// <summary>
    ///     Renders a Magentic orchestration message (initial plan, replan, or progress ledger) as trace text.
    /// </summary>
    /// <param name="title">The Magentic message category.</param>
    /// <param name="content">The message content, if any.</param>
    /// <returns>The rendered message text.</returns>
    public static string RenderMagenticMessage(string title, string? content)
    {
        StringBuilder message = new();

        message.AppendLine();
        message.AppendLine($"[Magentic {title}]");
        message.AppendLine(content);

        return message.ToString();
    }








    // --- Private Helper Methods ---








    /// <summary>
    ///     Renders a workflow output event and accumulates its payload as the capture flags ask: an
    ///     intermediate-tagged payload is a participant turn of the Magentic group orchestration, and a terminal
    ///     chat-message transcript is the group report its manager produced at completion.
    /// </summary>
    /// <param name="trace">The trace being built.</param>
    /// <param name="responseBuffers">The per-render streaming buffers, keyed by response stream.</param>
    /// <param name="outputEvent">The output event to render.</param>
    private void RenderOutputEvent(StringBuilder trace, Dictionary<string, (string Agent, StringBuilder Text)> responseBuffers, WorkflowOutputEvent outputEvent)
    {
        bool isIntermediate = outputEvent.HasTag(OutputTag.Intermediate);

        switch (outputEvent.Data)
        {
            case AgentResponseUpdate update:
            {
                RenderAgentResponseUpdate(trace, responseBuffers, update, null, isIntermediate);
                break;
            }

            case AgentResponse response:
            {
                AppendAgentResponse(trace, response);

                if (isIntermediate)
                {
                    CaptureIntermediateText(null, GetAgentName(response.AgentId), ExtractAgentResponseText(response));
                }

                break;
            }

            case ICollection<ChatMessage> messages:
            {
                foreach (ChatMessage message in messages)
                {
                    AppendChatMessage(trace, message);
                }

                break;
            }

            case ChatMessage message:
            {
                AppendChatMessage(trace, message);

                if (isIntermediate)
                {
                    CaptureIntermediateText(null, GetSpeaker(message), GetMessageText(message));
                }

                break;
            }

            default:
            {
                trace.AppendLine(isIntermediate ? $"[INTERMEDIATE OUTPUT] {DataOrNone(outputEvent.Data)}" : $"Workflow output: {DataOrNone(outputEvent.Data)}");
                break;
            }
        }

        // A terminal chat-message transcript is the group report the manager produced at completion.
        if (!isIntermediate && outputEvent.Data is IReadOnlyList<ChatMessage> transcript)
        {
            CaptureFinalReport(transcript);
        }
    }








    /// <summary>
    ///     Renders an event's payload by payload shape: chat message collections, single messages, streamed
    ///     updates, and final agent responses. This is the fallback that keeps the payload of any event whose
    ///     event type is not individually matched accounted for.
    /// </summary>
    /// <param name="trace">The trace being built.</param>
    /// <param name="responseBuffers">The buffered text, keyed by response stream.</param>
    /// <param name="data">The payload to render.</param>
    /// <param name="unhandledPayloadText">Rendered when the payload shape is not recognized; blank to render nothing.</param>
    /// <remarks>
    ///     An unmatched event type carries no tag knowledge, so its streamed updates never capture: only event
    ///     types the renderer knows are output events can carry the intermediate tag.
    /// </remarks>
    private void RenderPayload(StringBuilder trace, Dictionary<string, (string Agent, StringBuilder Text)> responseBuffers, object? data, string unhandledPayloadText)
    {
        switch (data)
        {
            case ICollection<ChatMessage> messages:
            {
                foreach (ChatMessage message in messages)
                {
                    AppendChatMessage(trace, message);
                }

                break;
            }

            case ChatMessage message:
            {
                AppendChatMessage(trace, message);
                break;
            }

            case AgentResponseUpdate update:
            {
                RenderAgentResponseUpdate(trace, responseBuffers, update, null, false);
                break;
            }

            case AgentResponse response:
            {
                AppendAgentResponse(trace, response);
                break;
            }

            default:
            {
                if (unhandledPayloadText.Length > 0)
                {
                    trace.AppendLine(unhandledPayloadText);
                }

                break;
            }
        }
    }
}





/// <summary>
///     One intermediate message a Magentic group orchestration yielded, accumulated by the trace renderer.
/// </summary>
/// <param name="Agent">The agent that produced the message.</param>
/// <param name="Text">The message text, accumulated across the updates of its response stream.</param>
public sealed record IntermediateMessage(string Agent, string Text);
