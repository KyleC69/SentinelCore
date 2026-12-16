// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         DirectAnswerExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  121412



using Microsoft.Extensions.Options;

using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Contracts;




namespace SentinelCore.Orchestrations.Workflows.Executors;





[YieldsOutput(typeof(ChatMessage))]
[SendsMessage(typeof(ChatMessage))]
public sealed partial class DirectAnswerExecutor(AIAgent agent, AgentSession session, ISystemReporter reporter, IOptionsMonitor<OrchestrationOptions> orchestration) : Executor<ChatMessage, ChatMessage>("DirectAnswer")
{
    private readonly AIAgent _agent = agent ?? throw new ArgumentNullException(nameof(agent));
    private readonly ISystemReporter _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
    private readonly AgentSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private readonly IOptionsMonitor<OrchestrationOptions> _orchestration = orchestration ?? throw new ArgumentNullException(nameof(orchestration));








    /// <summary>
    ///     Main executor entry point called by the MAF dispatcher. The agent's answer is yielded to the operator;
    ///     a missing prompt or answer yields a fallback notice. Nothing is dispatched, because this executor is terminal.
    /// </summary>
    /// <param name="input">The <see cref="ChatMessage" /> containing the prompt for the agent.</param>
    /// <param name="context">The <see cref="IWorkflowContext" /> for yielding output.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    ///     <see langword="null" /> — the answer reached the operator through the yield, so there is nothing to dispatch.
    /// </returns>
    public override async ValueTask<ChatMessage> HandleAsync(ChatMessage input, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input.Text))
        {
            _reporter.ReportWarning($"[{Id}] The request carries no prompt text, so no answer can be produced.");
            await context.YieldOutputAsync(new ChatMessage(ChatRole.Assistant, "⚠️ No prompt text was supplied, so no answer was produced."), cancellationToken).ConfigureAwait(false);
            return null!;
        }

        AgentResponse response = await _agent.RunAsync(input, _session, null, cancellationToken).WaitAsync(_orchestration.CurrentValue.AgentCallTimeout, cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(response.Text))
        {
            _reporter.ReportWarning($"[{Id}] The agent produced no answer text.");
            await context.YieldOutputAsync(new ChatMessage(ChatRole.Assistant, "⚠️ The agent produced no answer text for this request."), cancellationToken).ConfigureAwait(false);
            return null!;
        }

        ChatMessage answer = new(ChatRole.Assistant, response.Text);
        await context.YieldOutputAsync(answer, cancellationToken).ConfigureAwait(false);

        // Terminal executor: the yield above is this node's only egress.
        return null!;
    }
}
