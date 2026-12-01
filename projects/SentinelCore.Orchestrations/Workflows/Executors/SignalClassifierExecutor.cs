// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         SignalClassifierExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  112518



using SentinelCore.CaseFlowEngine.Infrastructure;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Agents;
using SentinelCore.Orchestrations.Agents.AgentPresets;
using SentinelCore.Orchestrations.Infrastructure;
using SentinelCore.Orchestrations.Models;
using SentinelCore.Security.Sources;



namespace SentinelCore.Orchestrations.Workflows.Executors;



/// <summary>
///     Classifies an investigation signal and generates the structured
///     <see cref="InvestigationObjective" /> that defines the investigative goal for a case.
/// </summary>
/// <remarks>
///     The classifier agent is created per invocation from the factory preset; the objective
///     is stamped Internal and yielded for downstream workflow steps, and a turn token is
///     sent to hand control back to the orchestrating loop.
/// </remarks>
[YieldsOutput(typeof(ChatMessage))]
[SendsMessage(typeof(ChatMessage))]
[SendsMessage(typeof(TurnToken))]
public sealed partial class SignalClassifierExecutor : SentinelExecutorBase
{
    private AIAgent? _agent;
    private readonly ISentinelAgentFactory _agentfactory;

    /// <summary>
    ///     Initializes a new instance of the <see cref="SignalClassifierExecutor" /> class.
    /// </summary>
    /// <param name="agentFactory">The factory creating the classifier agent per invocation.</param>
    /// <param name="reporter">The system reporter for logging and event publishing.</param>
    /// <exception cref="ArgumentNullException">Thrown when any parameter is <see langword="null" />.</exception>
    public SignalClassifierExecutor(ISentinelAgentFactory agentFactory, ISystemReporter reporter) : base("SignalClassifierExecutor", reporter, ExecutorOutputPolicy.CreateExplicitYieldsOnly())
    {
        _agentfactory = agentFactory ?? throw new ArgumentNullException(nameof(agentFactory));
    }

    /// <summary>
    ///     Entry: classifies the signal and generates the investigation objective via the
    ///     classifier agent. Tracing, reporting, null validation, cancellation propagation,
    ///     and timeout/fault fallbacks are owned by the <see cref="SentinelExecutorBase" />
    ///     envelope; the body performs the agent call and internal-message stamping only.
    /// </summary>
    /// <param name="message">The signal message to classify.</param>
    /// <param name="context">The workflow context for yielding and messaging.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The stamped internal message carrying the objective text.</returns>
    [MessageHandler]
    public ValueTask<ChatMessage> GenerateInvestigationObjectiveAsync(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        return RunAsync<ChatMessage?, ChatMessage>(message, context, async (ctx, ct) =>
                {
                    // The envelope validated non-null input before invoking this body.
                    ChatMessage inbound = message!;

                    await ExecutorProgress.EmitAsync(ctx, Reporter, $"[{Id}] Entry: classifying signal and generating the investigation objective.", ct).ConfigureAwait(false);

                    _agent = await _agentfactory.CreateAgentAsync(AgentPreset.ClassifierAgent, AgentToolSelection.None, AgentInstructionConstants.SENTINELCORE_OBJECTIVE_GEN, ChatResponseFormat.ForJsonSchema<InvestigationObjective>(), ct);
                    Throw.IfNull(_agent);

                    // Mark the long agent call in the event stream so a stalled run's history names this exact phase.
                    await ExecutorProgress.EmitAsync(ctx, Reporter, $"[{Id}] Invoking classifier agent (per-call budget: {WorkflowBase.AgentCallTimeout.TotalMinutes:0} min).", ct).ConfigureAwait(false);

                    AgentSession session = await _agent.CreateSessionAsync(ct);
                    AgentResponse<InvestigationObjective> response = await _agent.RunAsync<InvestigationObjective>(inbound, session, null, null, ct).WaitAsync(WorkflowBase.AgentCallTimeout, ct);

                    await ExecutorProgress.EmitAsync(ctx, Reporter, $"[{Id}] Classifier agent responded with the investigation objective.", ct).ConfigureAwait(false);

                    if (response.Result.OriginalSignal.IsWhiteSpace())
                    {
                        Reporter.ReportError($"Failed to generate InvestigationObjective from message: {inbound.Text}");
                        ChatMessage errmsg = new(ChatRole.Assistant, $"Failed to generate InvestigationObjective from message: {inbound.Text}");
                        await ctx.SendMessageAsync(errmsg, ct);
                        return errmsg;
                    }

                    // Stamp internal message for tracking and provenance within the workflow.
                    ChatMessage msg = new(ChatRole.User, response.Text);
                    msg.WithMessageSource(SentinelSources.Internal);

                    // Yield the internal message to the workflow context for use in subsequent workflow steps.
                    await ctx.YieldOutputAsync(msg, ct);
                    await ctx.SendMessageAsync(new TurnToken(true), cancellationToken: ct);
                    return msg;
                },
            static reason => new ChatMessage(ChatRole.Assistant, reason == FallbackReason.Timeout ? "Signal classification timed out; a fallback objective was returned." : "Signal classification failed; a fallback objective was returned."),
            cancellationToken);
    }
}