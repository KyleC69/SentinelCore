// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         DirectAnswerExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  121010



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
/// <param name="agent">Model-backed AIAgent used to generate the answer for the workflow step. Must be non-null.</param>
/// <param name="session">The persistent agent session for conversational consistency. Must be non-null.</param>
/// <param name="reporter">ISystemReporter used to emit informational and error reports during execution.</param>
[YieldsOutput(typeof(ChatMessage))]
[SendsMessage(typeof(ChatMessage))]
public sealed partial class DirectAnswerExecutor(AIAgent agent, AgentSession session, ISystemReporter reporter)
    : Executor<ChatMessage, ChatMessage>("DirectAnswer")
{
    private readonly AIAgent _agent = agent ?? throw new ArgumentNullException(nameof(agent));
    private readonly ISystemReporter _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
    private readonly AgentSession _session = session ?? throw new ArgumentNullException(nameof(session));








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


        AgentResponse agResponse = await _agent.RunAsync(instructions, _session, null, cancellationToken).WaitAsync(WorkflowBase.AgentCallTimeout, cancellationToken).ConfigureAwait(false);


        if (string.IsNullOrWhiteSpace(agResponse.Text))
        {
            _reporter.ReportWarning($"[{Id}] agent returned an empty response.");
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








    /// <summary>
    ///     Main executor entry point called by the MAF dispatcher. The agent's answer is returned so the typed base
    ///     dispatches and yields it; a missing prompt or answer yields a fallback notice and dispatches nothing.
    /// </summary>
    /// <param name="input">The <see cref="ChatMessage" /> containing the prompt for the agent.</param>
    /// <param name="context">The <see cref="IWorkflowContext" /> for yielding output.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The agent's answer, or <see langword="null" /> when no answer was produced and nothing may be dispatched.</returns>
    public override async ValueTask<ChatMessage> HandleAsync(ChatMessage input, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        string prompt = await ResolvePromptAsync(input, context, cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(prompt))
        {
            _reporter.ReportWarning($"[{Id}] had no prompt on the message or in shared state.");
            await context.YieldOutputAsync(new ChatMessage(ChatRole.Assistant, "I am unable to provide a response at this time."), cancellationToken).ConfigureAwait(false);
            return null!;
        }

        ChatMessage answer = await AnswerAsync(prompt, input, context, cancellationToken).ConfigureAwait(false);

        if (answer.Text.Length == 0)
        {
            await context.YieldOutputAsync(new ChatMessage(ChatRole.Assistant, "I am unable to provide a response at this time."), cancellationToken).ConfigureAwait(false);
            return null!;
        }

        return answer;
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

        _reporter.ReportInfo($"[{Id}] Prompt resolved. Length: {prompt.Length}");

        return prompt;
    }
}
