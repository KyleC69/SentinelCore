// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         WorkflowBase.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

using Microsoft.Agents.AI.Workflows.Specialized.Magentic;
using Microsoft.Extensions.Logging;

using SentinelCore.Contracts.Abstractions;
using SentinelCore.Orchestrations.Exceptions;
using SentinelCore.Orchestrations.Services;




namespace SentinelCore.Orchestrations.Workflows;





/// <summary>
///     Base class for all workflow orchestrations. Provides common utilities,
///     state management, and event processing capabilities.
/// </summary>
public abstract class WorkflowBase
{

    protected IWorkflowEventProcessor? _eventProcessor;
    protected ILogger<WorkflowBase> _logger;
    protected ILoggerFactory _loggerFactory;
    protected ISystemReporter _reporter;

    // Resolved once per workflow instance so per-event logging appends to a single file
    // instead of creating a new timestamped file for every event.
    private string? _workflowEventLogFilePath;

    // Held open for the whole run so per-event logging costs one buffered write instead of a
    // file open/write/close cycle per workflow event. The streaming loop awaited that cycle for
    // every event, including multi-kilobyte agent response updates.
    private StreamWriter? _workflowEventWriter;
    private readonly object _workflowEventWriterLock = new();

    /// <summary>
    ///     Upper bound for a single agent invocation inside an executor so a hung model call surfaces as a
    ///     reported, named timeout instead of silently consuming the whole run budget. Generous enough for
    ///     legitimate multi-turn tool-using calls; the run-wide <see cref="ExecutionTimeout" /> still bounds
    ///     the run as a whole.
    /// </summary>
    public static readonly TimeSpan AgentCallTimeout = TimeSpan.FromMinutes(5);

    /// <summary>Upper bound for creating every agent the workflow needs.</summary>
    protected static readonly TimeSpan AgentInitializationTimeout = TimeSpan.FromMinutes(5);

    /// <summary>Upper bound for the classifier agent call that produces the investigation objective.</summary>
    protected static readonly TimeSpan ClassificationTimeout = TimeSpan.FromMinutes(10);

    /// <summary>
    ///     Upper bound for the whole streaming run so a stalled provider or executor cannot block termination.
    ///     Shared by every orchestration; on expiry the run is reported as a stall, cancelled, and disposed.
    /// </summary>
    public static readonly TimeSpan ExecutionTimeout = TimeSpan.FromMinutes(10);

    /// <summary>
    ///     Upper bound for a nested sub-workflow run (currently the Magentic evidence-gathering team) so a
    ///     stalled team is reported as a named sub-workflow timeout through the executor envelope's
    ///     TimeoutException taxonomy instead of silently draining the run-wide
    ///     <see cref="ExecutionTimeout" /> budget and cancelling the whole workflow.
    /// </summary>
    public static readonly TimeSpan SubWorkflowTimeout = TimeSpan.FromMinutes(8);

    /// <summary>Upper bound for disposing the run once streaming has ended.</summary>
    protected static readonly TimeSpan RunShutdownTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Upper bound for starting the run and scheduling the turn token.</summary>
    protected static readonly TimeSpan RunStartupTimeout = TimeSpan.FromMinutes(2);








    protected WorkflowBase(ISystemReporter reporter, ILoggerFactory logger)
    {
        _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
        _loggerFactory = logger ?? throw new ArgumentNullException(nameof(logger));
        _logger = _loggerFactory.CreateLogger<WorkflowBase>();
    }








    protected static string FormatProgressLedger(MagenticProgressLedger ledger)
    {
        return string.Join(Environment.NewLine, $"Request satisfied: {ledger.IsRequestSatisfied}", $"In loop: {ledger.IsInLoop}", $"Making progress: {ledger.IsProgressBeingMade}", $"Next speaker: {ledger.NextSpeaker}", $"Instruction: {ledger.InstructionOrQuestion}");
    }








    /// <summary>
    ///     Gets the file path for workflow event logging in the LocalApplicationData\SentinelCore folder.
    /// </summary>
    /// <remarks>
    ///     The path is resolved once per workflow instance so per-event logging appends to a single
    ///     file for the whole run instead of creating one timestamped file per call.
    /// </remarks>
    /// <returns>The full path to the workflow event log file.</returns>
    protected string GetWorkflowEventLogFilePath()
    {
        if (_workflowEventLogFilePath is not null)
        {
            return _workflowEventLogFilePath;
        }

        lock (_workflowEventWriterLock)
        {
            if (_workflowEventLogFilePath is not null)
            {
                return _workflowEventLogFilePath;
            }

            string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string logFileName = $"WorkflowEvents_{timestamp}.log";
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string sentinelCoreFolder = Path.Combine(localAppData, "SentinelCore");

            // Ensure the directory exists
            Directory.CreateDirectory(sentinelCoreFolder);

            _workflowEventLogFilePath = Path.Combine(sentinelCoreFolder, logFileName);

            return _workflowEventLogFilePath;
        }
    }








    /// <summary>
    ///     Releases the workflow event log writer, flushing anything still buffered.
    /// </summary>
    /// <remarks>
    ///     A workflow run owns the writer for the length of the run, so the run must call this in a
    ///     <c>finally</c> block. A flush failure is reported and swallowed: diagnostics must never
    ///     fail a run.
    /// </remarks>
    protected void CloseWorkflowEventLog()
    {
        StreamWriter? writer;

        lock (_workflowEventWriterLock)
        {
            writer = _workflowEventWriter;
            _workflowEventWriter = null;
        }

        if (writer is null)
        {
            return;
        }

        try
        {
            writer.Flush();
            writer.Dispose();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to close the workflow event log: {ex.Message}");
        }
    }








    /// <summary>
    ///     Appends one formatted event line to the workflow event log, opening the writer on first use.
    /// </summary>
    /// <param name="line">The fully formatted log line, including its trailing newline.</param>
    /// <exception cref="IOException">Thrown when the log file cannot be opened or written.</exception>
    /// <remarks>
    ///     The writer is held for the run; each call is one buffered write. A logging fault is the
    ///     caller's to report and swallow.
    /// </remarks>
    private void AppendWorkflowEventLine(string line)
    {
        lock (_workflowEventWriterLock)
        {
            if (_workflowEventWriter is null)
            {
                _workflowEventWriter = new StreamWriter(GetWorkflowEventLogFilePath(), append: true) { AutoFlush = false };
            }

            _workflowEventWriter.Write(line);
        }
    }








    /// <summary>
    ///     Writes the contents of an agent message (text, tool traffic, usage, and non-text content) to the console.
    /// </summary>
    /// <param name="agent">The name of the agent that produced the contents.</param>
    /// <param name="contents">The contents to write, if any.</param>
    protected static void LogAIContents(string agent, IEnumerable<AIContent>? contents)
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
                            Console.WriteLine($"[{agent}]");
                            Console.WriteLine(text.Text);
                            Console.WriteLine("");
                        }

                        break;
                    }

                case FunctionCallContent functionCall:
                    {
                        Console.WriteLine($"[{agent}] [tool-call] " + $"{functionCall.Name}({functionCall.Arguments})");

                        Console.WriteLine("");
                        break;
                    }

                case FunctionResultContent functionResult:
                    {
                        Console.WriteLine($"[{agent}] [tool-result] " + $"{functionResult.CallId} -> {functionResult.Result}");

                        Console.WriteLine("");
                        break;
                    }

                case UsageContent usage:
                    {
                        Console.WriteLine($"[{agent}] [usage] " + $"Input={usage.Details?.InputTokenCount ?? 0}, " + $"Output={usage.Details?.OutputTokenCount ?? 0}");

                        break;
                    }

                case DataContent data:
                    {
                        Console.WriteLine($"[{agent}] [data] {data.MediaType}");

                        break;
                    }

                case UriContent uri:
                    {
                        Console.WriteLine($"[{agent}] [uri] {uri.Uri}");

                        break;
                    }

                default:
                    {
                        Console.WriteLine($"[{agent}] [content:{content.GetType().Name}]");

                        Console.WriteLine(content.ToString());

                        break;
                    }
            }
        }
    }








    /// <summary>
    ///     Logs a workflow event to the isolated workflow event log file.
    /// </summary>
    /// <param name="workflowEvent">The workflow event to log.</param>
    /// <param name="token">A <see cref="CancellationToken" /> to observe while waiting for the task to complete.</param>
    /// <returns>A completed <see cref="Task" /> once the line has been buffered for writing.</returns>
    /// <remarks>
    ///     The line is written through a writer held for the whole run, so logging costs one buffered
    ///     write per event. Payload text — which can be tens of kilobytes per agent response update — is
    ///     formatted only when trace logging is enabled for this category; at information level the line
    ///     carries event shape and identity only.
    /// </remarks>
    protected Task LogWorkflowEventToFileAsync(WorkflowEvent workflowEvent, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        try
        {
            bool includePayload = _logger.IsEnabled(LogLevel.Trace);
            string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
            StringBuilder logEntry = new(160);

            logEntry.Append('[').Append(timestamp).Append("] ").Append(workflowEvent.GetType().Name);

            // Add event-specific details to the log entry
            switch (workflowEvent)
            {
                case AgentResponseUpdateEvent updateEvent:
                    logEntry.Append(" - Executor: ").Append(updateEvent.ExecutorId);
                    logEntry.Append(", ResponseId: ").Append(updateEvent.Update.ResponseId ?? "null");
                    logEntry.Append(", MessageId: ").Append(updateEvent.Update.MessageId ?? "null");
                    logEntry.Append(", Contents Count: ").Append(updateEvent.Update.Contents.Count);

                    if (includePayload)
                    {
                        logEntry.Append(", Text: \"").Append(updateEvent.Update.Text).Append('"');
                    }

                    break;

                case ExecutorCompletedEvent completedEvent:
                    logEntry.Append(" - Executor: ").Append(completedEvent.ExecutorId);
                    break;

                case MagenticPlanCreatedEvent planCreated:
                    logEntry.Append(" - Plan Length: ").Append(planCreated.FullTaskLedger.Text?.Length ?? 0).Append(" chars");
                    break;

                case MagenticReplannedEvent replanned:
                    logEntry.Append(" - Replan Length: ").Append(replanned.FullTaskLedger.Text?.Length ?? 0).Append(" chars");
                    break;

                case MagenticProgressLedgerUpdatedEvent progressUpdated:
                    MagenticProgressLedger ledger = progressUpdated.ProgressLedger;
                    logEntry.Append(" - Satisfied: ").Append(ledger.IsRequestSatisfied);
                    logEntry.Append(", InLoop: ").Append(ledger.IsInLoop);
                    logEntry.Append(", Progressing: ").Append(ledger.IsProgressBeingMade);
                    logEntry.Append(", NextSpeaker: ").Append(ledger.NextSpeaker ?? "null");
                    break;

                case WorkflowOutputEvent outputEvent:
                    logEntry.Append(" - Data Type: ").Append(outputEvent.Data?.GetType().FullName ?? "null");

                    if (includePayload && outputEvent.Data is not null)
                    {
                        logEntry.Append(", Data: ").Append(outputEvent.Data.ToString());
                    }

                    break;

                case WorkflowErrorEvent workflowError:
                    logEntry.Append(" - Exception: ").Append(workflowError.Exception?.Message ?? "Unknown error");
                    if (workflowError.Exception is not null)
                    {
                        logEntry.Append(" - Type: ").Append(workflowError.Exception.GetType().FullName);
                    }

                    break;

                case ExecutorFailedEvent executorFailed:
                    logEntry.Append(" - Executor: ").Append(executorFailed.ExecutorId);
                    logEntry.Append(" - Error: ").Append(executorFailed.Data?.ToString() ?? "unknown error");
                    break;

                case ExecutorInvokedEvent executorInvokedEvent:
                    logEntry.Append(" - Executor: ").Append(executorInvokedEvent.ExecutorId);
                    break;

                default:
                    logEntry.Append(" - No additional details");
                    break;
            }

            logEntry.AppendLine();

            AppendWorkflowEventLine(logEntry.ToString());
        }
        catch (Exception ex)
        {
            // Don't let logging failures break the workflow
            Console.WriteLine($"Failed to log workflow event to file: {ex.Message}");
        }

        return Task.CompletedTask;
    }








    /// <summary>
    ///     Writes a visual separator to the console between logical sections of harness output.
    /// </summary>
    private static void PrintLogSpace()
    {
        Console.WriteLine(Environment.NewLine);
        Console.WriteLine(new string('-', 60));
    }








    /// <summary>
    ///     To process non-streaming workflow run events
    /// </summary>
    /// <param name="run"></param>
    /// <param name="token"></param>
    /// <returns>Task</returns>
    private async Task ProcessResults(Run run, CancellationToken token)
    {
        const bool ShowToolCalls = true;
        const bool ShowToolResults = true;
        const bool ShowAgentMessages = false;
        const bool ShowUnknownEvents = true;

        Dictionary<string, (string Agent, StringBuilder Text)> responseBuffers = new(StringComparer.Ordinal);



        static string GetSpeaker(ChatMessage message)
        {
            return message.AuthorName ?? message.Role.Value ?? "Unknown";
        }



        static string GetAgentName(string? agentId)
        {
            return string.IsNullOrWhiteSpace(agentId) ? "Agent" : agentId;
        }



        static string ExtractTextFromContents(IEnumerable<AIContent>? contents)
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

                }
            }

            return builder.ToString();
        }



        void AppendUpdateText(string responseId, string agent, string? text)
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



        Console.WriteLine("");
        Console.WriteLine("============================================================");
        Console.WriteLine("WORKFLOW TRACE");
        Console.WriteLine("============================================================");
        Console.WriteLine("");

        foreach (WorkflowEvent evt in run.OutgoingEvents)
        {
            await LogWorkflowEventToFileAsync(evt, token);

            switch (evt.Data)
            {
                //------------------------------------------------------------------
                // COLLECTION OF CHAT MESSAGES
                //------------------------------------------------------------------
                case ICollection<ChatMessage> messages:
                    {
                        foreach (ChatMessage message in messages)
                        {
                            string speaker = GetSpeaker(message);

                            string text = !string.IsNullOrWhiteSpace(message.Text) ? message.Text : ExtractTextFromContents(message.Contents);

                            if (ShowAgentMessages && !string.IsNullOrWhiteSpace(text))
                            {
                                Console.WriteLine($"[{speaker}]");
                                Console.WriteLine(text);
                                Console.WriteLine("");
                            }

                            if (ShowToolCalls || ShowToolResults)
                            {
                                LogAIContents(speaker, message.Contents);
                            }
                        }

                        break;
                    }

                //------------------------------------------------------------------
                // SINGLE CHAT MESSAGE
                //------------------------------------------------------------------
                case ChatMessage message:
                    {
                        string speaker = GetSpeaker(message);

                        string text = !string.IsNullOrWhiteSpace(message.Text) ? message.Text : ExtractTextFromContents(message.Contents);

                        if (ShowAgentMessages && !string.IsNullOrWhiteSpace(text))
                        {
                            Console.WriteLine($"[{speaker}]");
                            Console.WriteLine(text);
                            Console.WriteLine("");
                        }

                        if (ShowToolCalls || ShowToolResults)
                        {
                            LogAIContents(speaker, message.Contents);
                        }

                        break;
                    }

                //------------------------------------------------------------------
                // RESPONSE UPDATES
                //------------------------------------------------------------------
                case AgentResponseUpdate update:
                    {
                        string responseId = update.ResponseId ?? update.MessageId ?? Guid.NewGuid().ToString();

                        string agent = GetAgentName(update.AgentId);

                        string updateText = !string.IsNullOrWhiteSpace(update.Text) ? update.Text : ExtractTextFromContents(update.Contents);

                        AppendUpdateText(responseId, agent, updateText);

                        if (ShowToolCalls || ShowToolResults)
                        {
                            LogAIContents(agent, update.Contents);
                        }

                        break;
                    }

                //------------------------------------------------------------------
                // FINAL AGENT RESPONSE
                //------------------------------------------------------------------
                case AgentResponse response:
                    {
                        string agent = GetAgentName(response.AgentId);

                        string text = !string.IsNullOrWhiteSpace(response.Text) ? response.Text : string.Join(Environment.NewLine, response.Messages?.SelectMany(m => m.Contents).OfType<TextContent>().Select(t => t.Text) ?? Enumerable.Empty<string>());

                        if (ShowAgentMessages && !string.IsNullOrWhiteSpace(text))
                        {
                            Console.WriteLine("");
                            Console.WriteLine("============================================================");
                            Console.WriteLine($"FINAL RESPONSE : {agent}");
                            Console.WriteLine("============================================================");
                            Console.WriteLine(text);
                            Console.WriteLine("");
                        }

                        if (response.Messages is not null)
                        {
                            foreach (ChatMessage msg in response.Messages)
                            {
                                LogAIContents(GetSpeaker(msg), msg.Contents);
                            }
                        }

                        break;
                    }

                //------------------------------------------------------------------
                // UNKNOWN
                //------------------------------------------------------------------
                default:
                    {
                        if (ShowUnknownEvents)
                        {
                            Console.WriteLine($"[UNHANDLED] {evt.Data?.GetType().FullName ?? "<null>"}");
                        }

                        break;
                    }
            }
        }

        if (responseBuffers.Count > 0)
        {
            Console.WriteLine("");
            Console.WriteLine("============================================================");
            Console.WriteLine("REHYDRATED AGENT RESPONSES");
            Console.WriteLine("============================================================");
            Console.WriteLine("");

            foreach ((string Agent, StringBuilder Text) response in responseBuffers.Values)
            {
                if (response.Text.Length == 0)
                {
                    continue;
                }

                Console.WriteLine($"[{response.Agent}]");
                Console.WriteLine(response.Text.ToString());
                Console.WriteLine("");
            }
        }

        Console.WriteLine("");
        Console.WriteLine("============================================================");
        Console.WriteLine("END OF RUN");
        Console.WriteLine("============================================================");
    }
























    /// <summary>
    ///     The shared run boundary for streaming orchestrations: reads the run's event stream with the
    ///     cancellation taxonomy every orchestration must preserve (caller cancellation propagates
    ///     unchanged; budget-expiry cancellation reports a stall snapshot and surfaces as
    ///     <see cref="SentinelCoreExecutionException" />), records every event in the run tracker, warns
    ///     on output-less runs, and disposes the enumerator, the run, and the linked
    ///     <see cref="CancellationTokenSource" /> in the ownership order the MAF run requires.
    /// </summary>
    /// <remarks>
    ///     Template method. Subclasses customize through <see cref="ObserveRunEventAsync" /> (per-event
    ///     development pathways) and <see cref="OnRunStreamEnded" /> (terminal cleanup after the CTS is
    ///     disposed). The stall message names the orchestration via <see cref="RunSubject" />.
    /// </remarks>
    /// <param name="run">The started streaming run.</param>
    /// <param name="runTracker">The tracker recording the run's lifecycle.</param>
    /// <param name="executionCts">The linked cancellation source backing the run's token.</param>
    /// <param name="callerToken">The caller's cancellation token, used to distinguish user cancellation from budget expiry.</param>
    /// <returns>The asynchronous stream of <see cref="WorkflowEvent" /> instances produced by the run.</returns>
    /// <remarks>
    ///     Internal rather than protected because <see cref="WorkflowRunTracker" /> is internal; every
    ///     orchestration consuming this template lives in the same assembly.
    /// </remarks>
    internal async IAsyncEnumerable<WorkflowEvent> WatchRunStreamAsync(StreamingRun run, WorkflowRunTracker runTracker, CancellationTokenSource executionCts, [EnumeratorCancellation] CancellationToken callerToken)
    {
        IAsyncEnumerator<WorkflowEvent> stream = run.WatchStreamAsync(blockOnPendingRequest: false, cancellationToken: executionCts.Token).GetAsyncEnumerator(callerToken);

        try
        {
            try
            {
                while (true)
                {
                    WorkflowEvent currentEvent;

                    try
                    {
                        if (!await stream.MoveNextAsync().ConfigureAwait(false))
                        {
                            break;
                        }

                        currentEvent = stream.Current;
                    }
                    catch (OperationCanceledException) when (callerToken.IsCancellationRequested)
                    {
                        // The caller (or app shutdown) cancelled the run, so it propagates unchanged.
                        throw;
                    }
                    catch (OperationCanceledException oce) when (executionCts.IsCancellationRequested)
                    {
                        // Only the shared execution budget can cancel the linked source without the caller's
                        // token, so report a stall snapshot before surfacing the cancellation as a
                        // descriptive failure named for this orchestration.
                        _reporter.ReportError(runTracker.BuildSnapshot($"was cancelled because its {RunSubject} execution budget expired (stall cancellation)"), oce);
                        throw new SentinelCoreExecutionException($"The {RunSubject} did not finish within its {ExecutionTimeout.TotalMinutes:0}-minute execution budget and was cancelled.", oce);
                    }

                    runTracker.RecordEvent(currentEvent);

                    await ObserveRunEventAsync(currentEvent, executionCts.Token).ConfigureAwait(false);

                    yield return currentEvent;
                }

                if (runTracker.OutputCount == 0)
                {
                    _reporter.ReportWarning(runTracker.BuildSnapshot("ended without yielding any output"));
                }
            }
            finally
            {
                // The stream enumerator is disposed before the run, mirroring the prior await-foreach ordering.
                await stream.DisposeAsync().ConfigureAwait(false);
                await run.DisposeAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            // Dispose the linked CTS only after the stream and the run are disposed, so nothing still
            // referencing the run's token can observe a disposed source. Terminal cleanup runs last.
            executionCts.Dispose();

            OnRunStreamEnded();
        }
    }

    /// <summary>The noun this orchestration is named by in stall and budget reporting. Virtual: only orchestrations that run the shared template name themselves; harness orchestrations that bypass the template are not forced to.</summary>
    protected virtual string RunSubject => "workflow";

    /// <summary>
    ///     Per-event hook for subclass development pathways (event logging, console echo, accumulator
    ///     routing). Runs after the tracker records the event and before the event is yielded.
    /// </summary>
    /// <param name="workflowEvent">The event that was just observed.</param>
    /// <param name="token">The run's cancellation token.</param>
    /// <returns>A task representing the observation.</returns>
    protected virtual Task ObserveRunEventAsync(WorkflowEvent workflowEvent, CancellationToken token) => Task.CompletedTask;

    /// <summary>
    ///     Terminal cleanup hook, invoked once after the stream, run, and CTS are released. Subclasses
    ///     flush run-scoped resources here (event log writer, accumulators, execution gates).
    /// </summary>
    protected virtual void OnRunStreamEnded()
    {
    }











    /// <summary>
    ///     Reports an execution failure to the console and to the system reporter without terminating the harness.
    /// </summary>
    /// <param name="message">A description of the failure.</param>
    /// <param name="exception">The exception that caused the failure, if any.</param>
    protected void ReportExecutionFailure(string message, Exception? exception = null)
    {
        try
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.Error.WriteLine(exception is null ? message : $"{message}{Environment.NewLine}{exception}");
        }
        finally
        {
            Console.ResetColor();
        }

        _reporter.ReportError(message, exception);
    }








    /// <summary>
    ///     Writes the final conversation transcript and report to the Debug window.
    /// </summary>
    /// <remarks>
    ///     This is the only harness output that belongs in the Debug window; every other output is console output.
    ///     <see cref="Trace" /> is used instead of <see cref="Debug" /> because <see cref="Debug" /> calls are compiled out of
    ///     Release builds, which silently suppressed the transcript, and it is flushed immediately so the transcript is
    ///     visible before the harness process exits.
    /// </remarks>
    /// <param name="transcript">The final conversation transcript, if the workflow produced one.</param>
    /// <param name="reportText">The final report text, if the workflow produced one.</param>
    public static void WriteFinalTranscriptToDebugWindow(IReadOnlyList<ChatMessage>? transcript, string? reportText)
    {
        StringBuilder output = new();
        output.AppendLine();
        output.AppendLine(new('=', 80));
        output.AppendLine("Final Conversation Transcript:");
        output.AppendLine(new('=', 80));
        output.AppendLine();

        if (transcript is { Count: > 0 })
        {
            foreach (ChatMessage message in transcript)
            {
                output.AppendLine($"{message.AuthorName ?? message.Role.ToString()}: {message.Text}");
                output.AppendLine();
            }
        }
        else
        {
            output.AppendLine("(the workflow produced no conversation transcript)");
            output.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(reportText))
        {
            output.AppendLine(new('=', 80));
            output.AppendLine("Final Report:");
            output.AppendLine(new('=', 80));
            output.AppendLine();
            output.AppendLine(reportText);
            output.AppendLine();
        }

        Trace.WriteLine(output.ToString());
        Trace.Flush();
    }








    /// <summary>
    ///     Writes a Magentic orchestration message (initial plan, replan, or progress ledger) to the console.
    /// </summary>
    /// <param name="title">The Magentic message category.</param>
    /// <param name="content">The message content, if any.</param>
    public static void WriteMagenticMessage(string title, string? content)
    {
        Console.WriteLine();
        Console.WriteLine($"[Magentic {title}]");
        Console.WriteLine(content);
    }








    /// <summary>
    ///     Writes a streamed agent update to the console and accumulates its text.
    /// </summary>
    /// <remarks>
    ///     The accumulated text is the fallback for runs that never emit a final output event, so the Debug window still
    ///     receives the last agent answer instead of nothing.
    /// </remarks>
    /// <param name="updateEvent">The streamed update event.</param>
    /// <param name="lastResponseId">The response identifier of the previously written update.</param>
    /// <param name="streamedAnswer">Accumulates the text of the response currently being streamed.</param>
    protected static void WriteStreamingUpdate(AgentResponseUpdateEvent updateEvent, ref string? lastResponseId, StringBuilder streamedAnswer)
    {
        string responseId = updateEvent.Update.ResponseId ?? updateEvent.Update.MessageId ?? updateEvent.ExecutorId;
        if (!string.Equals(responseId, lastResponseId, StringComparison.Ordinal))
        {
            if (lastResponseId is not null)
            {
                Console.WriteLine();
                Console.WriteLine();
            }

            Console.Write($"- Stream Update {updateEvent.ExecutorId}: ");
            lastResponseId = responseId;
            streamedAnswer.Clear();
        }

        if (!string.IsNullOrEmpty(updateEvent.Update.Text))
        {
            streamedAnswer.Append(updateEvent.Update.Text);
            Console.Write(updateEvent.Update.Text);
        }
    }
}
