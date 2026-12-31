// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         WorkflowBase.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using System.Text;

using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Services;




namespace SentinelCore.Orchestrations.Workflows;





/// <summary>
///     Base class for all workflow orchestrations. Provides common utilities,
///     state management
/// </summary>
public abstract class WorkflowBase
{

    protected IWorkflowEventProcessor? EventProcessor;
    protected ISystemReporter Reporter;








    protected WorkflowBase(ISystemReporter reporter, IWorkflowEventProcessor eventProcessor, OrchestrationOptions options)
    {
        Reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
        EventProcessor = eventProcessor;
        Options = options ?? throw new ArgumentNullException(nameof(options));
    }








    /// <summary>
    ///     Upper bound for creating every agent the workflow needs.
    /// </summary>
    protected TimeSpan AgentInitializationTimeout
    {
        get => Options.AgentInitializationTimeout;
    }

    /// <summary>Upper bound for the classifier agent call that produces the investigation objective.</summary>
    protected TimeSpan ClassificationTimeout
    {
        get => Options.ClassificationTimeout;
    }

    /// <summary>
    ///     Upper bound for the whole streaming run so a stalled provider or executor cannot block termination.
    ///     Shared by every orchestration; on expiry the run is reported as a stall, cancelled, and disposed.
    /// </summary>
    protected TimeSpan ExecutionTimeout
    {
        get => Options.ExecutionTimeout;
    }

    /// <summary>
    ///     The orchestration budgets in force for this workflow instance.
    /// </summary>
    /// <remarks>
    ///     The budgets are captured when the workflow is constructed, so a change applies to the next
    ///     host start. They are owned by <see cref="OrchestrationOptions" />, not declared here.
    /// </remarks>
    protected OrchestrationOptions Options { get; }

    /// <summary>Upper bound for disposing the run once streaming has ended.</summary>
    protected TimeSpan RunShutdownTimeout
    {
        get => Options.RunShutdownTimeout;
    }

    /// <summary>Upper bound for starting the run and scheduling the turn token.</summary>
    protected TimeSpan RunStartupTimeout
    {
        get => Options.RunStartupTimeout;
    }

    /// <summary>
    ///     Upper bound for a nested sub-workflow run (currently the Magentic evidence-gathering team) so a
    ///     stalled team is reported as a named sub-workflow timeout through the executor envelope's
    ///     TimeoutException taxonomy instead of silently draining the run-wide
    ///     <see cref="OrchestrationOptions.ExecutionTimeout" /> budget and cancelling the whole workflow.
    /// </summary>
    protected TimeSpan SubWorkflowTimeout
    {
        get => Options.SubWorkflowTimeout;
    }








    protected static string FormatProgressLedger(MagenticProgressLedger ledger)
    {
        return string.Join(Environment.NewLine, $"Request satisfied: {ledger.IsRequestSatisfied}", $"In loop: {ledger.IsInLoop}", $"Making progress: {ledger.IsProgressBeingMade}", $"Next speaker: {ledger.NextSpeaker}", $"Instruction: {ledger.InstructionOrQuestion}");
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

                case TextReasoningContent reasoning:
                {
                    if (!string.IsNullOrWhiteSpace(reasoning.Text))
                    {
                        Console.WriteLine($"[{agent}] [reasoning]");
                        Console.WriteLine(reasoning.Text);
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
    ///     Writes a visual separator to the console between logical sections of harness output.
    /// </summary>
    private static void PrintLogSpace()
    {
        Console.WriteLine(Environment.NewLine);
        Console.WriteLine(new string('-', 60));
    }








    /// <summary>
    ///     Processes the results of a non-streaming workflow run by handling various workflow events.
    ///     SINGLE POINT OF ENTRY for all workflow event processing, including chat messages, response updates, and final agent
    ///     responses.
    /// </summary>
    /// <param name="run">The workflow run containing the events to process.</param>
    /// <param name="token">A cancellation token to observe while waiting for the task to complete.</param>
    /// <remarks>
    ///     This method processes different types of workflow events, such as chat messages, response updates,
    ///     and final agent responses. It logs the events, extracts relevant information, and maintains a buffer
    ///     for agent responses. Additionally, it outputs workflow trace information to the console.
    /// </remarks>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public void ProcessResults(WorkflowEvent evt)
    {
        const bool SHOW_TOOL_CALLS = true;
        const bool SHOW_TOOL_RESULTS = true;
        const bool SHOW_AGENT_MESSAGES = true;
        const bool SHOW_UNKNOWN_EVENTS = true;
        const bool PRINT_MAGENTIC_TRANSCRIPT = true;
        const bool PRINT_FINAL_REPORT = false;

        Dictionary<string, (string Agent, StringBuilder Text)> responseBuffers = new(StringComparer.Ordinal);



        Console.WriteLine("");
        Console.WriteLine("============================================================");
        Console.WriteLine("WORKFLOW TRACE");
        Console.WriteLine("============================================================");
        Console.WriteLine("");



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

                    if (SHOW_AGENT_MESSAGES && !string.IsNullOrWhiteSpace(text))
                    {
                        Console.WriteLine($"[{speaker}]");
                        Console.WriteLine(text);
                        Console.WriteLine("");
                    }

                    if (SHOW_TOOL_CALLS || SHOW_TOOL_RESULTS)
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

                if (SHOW_AGENT_MESSAGES && !string.IsNullOrWhiteSpace(text))
                {
                    Console.WriteLine($"[{speaker}]");
                    Console.WriteLine(text);
                    Console.WriteLine("");
                }

                if (SHOW_TOOL_CALLS || SHOW_TOOL_RESULTS)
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

                if (SHOW_TOOL_CALLS || SHOW_TOOL_RESULTS)
                {
                    LogAIContents(agent, update.Contents);
                }

                break;
            }

            //------------------------------------------------------------------
            // FINAL AGENT RESPONSE
            //------------------------------------------------------------------
            // Used to display the final response from managers of group chat orchestrations, which may include a summary of the investigation or a final decision.
            case AgentResponse response:
            {
                string agent = GetAgentName(response.AgentId);

                string text = !string.IsNullOrWhiteSpace(response.Text) ? response.Text : string.Join(Environment.NewLine, response.Messages?.SelectMany(m => m.Contents).OfType<TextContent>().Select(t => t.Text) ?? Enumerable.Empty<string>());

                if (SHOW_AGENT_MESSAGES && !string.IsNullOrWhiteSpace(text))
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
                if (SHOW_UNKNOWN_EVENTS)
                {
                    Console.WriteLine($"[UNHANDLED] {evt.Data?.GetType().FullName ?? "<null>"}");
                }

                break;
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
        return;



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



        static string GetAgentName(string? agentId)
        {
            return string.IsNullOrWhiteSpace(agentId) ? "Agent" : agentId;
        }



        static string GetSpeaker(ChatMessage message)
        {
            return message.AuthorName ?? message.Role.Value ?? "Unknown";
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

                    // Streaming updates carry reasoning chunks as their own content type, so they are
                    // collected alongside text instead of being dropped when update.Text is empty.
                    case TextReasoningContent reasoningContent:
                        builder.Append(reasoningContent.Text);
                        break;

                }
            }

            return builder.ToString();
        }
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
}
