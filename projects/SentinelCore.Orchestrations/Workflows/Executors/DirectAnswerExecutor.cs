// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         DirectAnswerExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.Contracts.Abstractions;
using SentinelCore.Orchestrations.Agents;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Executes a direct-answer workflow step by invoking an AIAgent to produce a textual response, reporting progress and
///     returning the agent's text output.
///     Consider a safety valve for human operator escalation if the agent fails to produce a valid response.
///     Consider implementing a retry mechanism for transient failures in agent execution.
///     Consider a safety filter to validate the agent's output before yielding it to the workflow context.
/// </summary>
/// <remarks>
///     On failure, exceptions are reported to the reporter and a user-visible fallback message is yielded;
///     cancellation is re-thrown so cooperative cancellation propagates. The executor calls agent.RunAsync to obtain an
///     AgentResponse and yields the resulting text to the workflow via IWorkflowContext.YieldOutputAsync.
/// </remarks>
[YieldsOutput(typeof(ChatMessage))]
[SendsMessage(typeof(ChatMessage))]
public sealed partial class DirectAnswerExecutor : SentinelExecutorBase
{
    private readonly AIAgent _agent;
    private readonly AgentSession _session;








    /// <summary>
    ///     Initializes a new instance of the <see cref="DirectAnswerExecutor" /> class.
    /// </summary>
    /// <param name="agent">Model-backed AIAgent used to generate the answer for the workflow step.</param>
    /// <param name="session">The persistent agent session for conversational consistency.</param>
    /// <param name="reporter">ISystemReporter used to emit informational and error reports during execution.</param>
    public DirectAnswerExecutor(AIAgent agent, AgentSession session, ISystemReporter reporter) : base("DirectAnswer", reporter, ExecutorOutputPolicy.CreateExplicitEgress())
    {
        // Instance of TheCore agent used to generate answers for the workflow step. Must be non-null.
        _agent = agent ?? throw new ArgumentNullException(nameof(agent));

        // Persistent session for the agent, ensuring conversational context is maintained across invocations. Must be non-null.
        _session = session ?? throw new ArgumentNullException(nameof(session));
    }








    /// <summary>
    ///     Main executor entry point called by the MAF dispatcher. The canonical executor
    ///     scaffolding (tracing, reporting, null validation, cancellation propagation) and all egress
    ///     are supplied by the <see cref="SentinelExecutorBase" /> envelope; domain logic lives in
    ///     <see cref="ResolvePrompt" /> and <see cref="AnswerAsync" />.
    /// </summary>
    /// <param name="input">The <see cref="ChatMessage" /> containing the prompt for the agent.</param>
    /// <param name="context">The <see cref="IWorkflowContext" /> for yielding output.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The agent's answer, or <see langword="null" /> when the answer could not be produced.</returns>
    /// <exception cref="OperationCanceledException">Re-thrown when execution is cancelled so cancellation propagates.</exception>
    [MessageHandler]
    public async ValueTask HandleChatMessageAsync(ChatMessage? input, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        await this.RunAsync<ChatMessage?, ChatMessage>(input, context, async (ctx, ct) =>
        {
            // The envelope validated non-null input before invoking this body.
            string prompt = await ResolvePromptAsync(input!, ctx, ct).ConfigureAwait(false);

            if (string.IsNullOrWhiteSpace(prompt))
            {
                Reporter.ReportWarning($"[{Id}] had no prompt on the message or in shared state.");
                return StepOutcome<ChatMessage>.Halt("I am unable to provide a response at this time.");
            }

            ChatMessage answer = await AnswerAsync(prompt, input!, ctx, ct).ConfigureAwait(false);

            if (answer.Text.Length == 0)
            {
                return StepOutcome<ChatMessage>.Halt("I am unable to provide a response at this time.");
            }

            // The answer is both the operator-visible notice and the payload; it is never emitted twice.
            return StepOutcome<ChatMessage>.Continue(answer, answer.Text);
        }, "⚠️ An error occurred while processing your request.", cancellationToken).ConfigureAwait(false);
    }








    /// <summary>
    ///     Resolves the prompt to answer: the message text when present, otherwise the validated prompt
    ///     retained in shared state.
    /// </summary>
    /// <param name="input">The message passed to this executor.</param>
    /// <param name="context">The workflow context for shared-state reads.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The resolved prompt, or an empty string when none is available.</returns>
    private async ValueTask<string> ResolvePromptAsync(ChatMessage input, IWorkflowContext context, CancellationToken cancellationToken)
    {
        string prompt = input.Text;

        if (string.IsNullOrWhiteSpace(prompt))
        {
            ChatMessage? storedPrompt = await context.ReadStateAsync<ChatMessage>(WorkFlowStateKeys.PROMPT, "SharedState", cancellationToken).ConfigureAwait(false);
            prompt = storedPrompt?.Text ?? string.Empty;
        }

        Reporter.ReportInfo($"[{Id}] Prompt resolved. Length: {prompt.Length}");

        return prompt;
    }








    /// <summary>
    ///     Invokes the Core agent for a direct answer.
    /// </summary>
    /// <param name="prompt">The resolved prompt.</param>
    /// <param name="input">The message the answer is derived from; carries the conversation stamp.</param>
    /// <param name="context">The workflow context for progress markers.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The agent's answer, or a message with empty text when the agent produced none.</returns>
    private async ValueTask<ChatMessage> AnswerAsync(string prompt, ChatMessage input, IWorkflowContext context, CancellationToken cancellationToken)
    {
        List<ChatMessage> instructions =
        [
                new(ChatRole.System, AgentInstructionConstants.CURRENT_PLATFORM_DOMAIN_S),
                new(ChatRole.System, "Using the mcp tools in your toolbelt answer the questions ask of you. Do not fabricate answers."),
                new(ChatRole.User, prompt)
        ];

        // Mark the long agent call in the event stream so a stalled run's history names this exact phase.
        await ExecutorProgress.EmitAsync(context, Reporter, $"[{Id}] Invoking agent for the direct answer (per-call budget: {WorkflowBase.AgentCallTimeout.TotalMinutes:0} min).", cancellationToken).ConfigureAwait(false);

        AgentResponse agResponse = await _agent.RunAsync(instructions, _session, null, cancellationToken).WaitAsync(WorkflowBase.AgentCallTimeout, cancellationToken).ConfigureAwait(false);

        await ExecutorProgress.EmitAsync(context, Reporter, $"[{Id}] Agent responded with the direct answer.", cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(agResponse.Text))
        {
            Reporter.ReportWarning($"[{Id}] agent returned an empty response.");
            return new ChatMessage(ChatRole.Assistant, string.Empty);
        }

        ChatMessage result = new(ChatRole.Assistant, agResponse.Text);

        // Preserve the conversation stamp so the answer traces back to the message it answered.
        if (input.AdditionalProperties is { Count: > 0 } properties)
        {
            foreach (KeyValuePair<string, object?> property in properties)
            {
                result.AdditionalProperties ??= new();
                result.AdditionalProperties[property.Key] = property.Value;
            }
        }

        return result;
    }
}
