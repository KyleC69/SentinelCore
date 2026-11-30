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
///     Generates an InvestigationObjective that defines the investigative goal for a case.
/// </summary>
/// <remarks>
///     Attributed with YieldsOutput and intended for use by the agent pipeline to produce a structured
///     InvestigationObjective for downstream processing.
/// </remarks>
[YieldsOutput(typeof(ChatMessage))]
[SendsMessage(typeof(ChatMessage))]
[SendsMessage(typeof(TurnToken))]
public sealed partial class SignalClassifierExecutor : Executor
{
    private AIAgent? _agent;
    private readonly ISentinelAgentFactory _agentfactory;

    private readonly ISystemReporter _reporter;








    public SignalClassifierExecutor(ISentinelAgentFactory agentFactory, ISystemReporter reporter) : base("SignalClassifierExecutor", ExecutorOutputPolicy.CreateExplicitYieldsOnly())
    {
        _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
        _agentfactory = agentFactory ?? throw new ArgumentNullException(nameof(agentFactory));

    }








    /// <summary>
    ///     Gets the human-readable name of this executor, used in log messages and diagnostics.
    /// </summary>
    public required string Name { get; init; }








    [MessageHandler]
    public async ValueTask<ChatMessage> GenerateInvestigationObjectiveAsync(ChatMessage message, IWorkflowContext context, CancellationToken token)
    {
        Throw.IfNull(message);
        ExecutorActivity.Begin(Name);
        using ExecutorActivity.Scope handleActivity = ExecutorActivity.Handle(Name);
        List<ChatMessage> msgs = new();
        await ExecutorProgress.EmitAsync(context, _reporter, $"[{Name}] Entry: classifying signal and generating the investigation objective.", token).ConfigureAwait(false);


        _agent = await _agentfactory.CreateAgentAsync(AgentPreset.ClassifierAgent, AgentToolSelection.None, AgentInstructionConstants.SENTINELCORE_OBJECTIVE_GEN, ChatResponseFormat.ForJsonSchema<InvestigationObjective>(), token);
        Throw.IfNull(_agent);

        AgentSession session = await _agent.CreateSessionAsync(token);
        string classify = "The following signal should be classified and an InvestigationObjective should be generated based on its content. Provide as much information as you can on the signal, and be sure to respond with a Json object, no wrapping or additional commentary allowed.";

        msgs.Add(new ChatMessage(ChatRole.Assistant, classify));
        msgs.Add(message);

        // Mark the long agent call in the event stream so a stalled run's history names this exact phase.
        await ExecutorProgress.EmitAsync(context, _reporter, $"[{Name}] Invoking classifier agent (per-call budget: {WorkflowBase.AgentCallTimeout.TotalMinutes:0} min).", token).ConfigureAwait(false);

        // Use the AI agent to generate an initial InvestigationObjective from the message
        // Classifier will extrapolate the signal and generate an objective based on the message content.
        AgentResponse<InvestigationObjective> response = await _agent.RunAsync<InvestigationObjective>(msgs, session, null, null, token).WaitAsync(WorkflowBase.AgentCallTimeout, token);

        await ExecutorProgress.EmitAsync(context, _reporter, $"[{Name}] Classifier agent responded with the investigation objective.", token).ConfigureAwait(false);

        if (response.Result.OriginalSignal.IsWhiteSpace() || response.Result.OriginalSignal == null)
        {
            _reporter.ReportError($"Failed to generate InvestigationObjective from message: {message.Text}");
            var errmsg = new ChatMessage(ChatRole.Assistant, $"Failed to generate InvestigationObjective from message: {message.Text}");
            await context.SendMessageAsync(errmsg, token);
            return errmsg;
        }

        ChatMessage msg = new(ChatRole.User, response.Text);
        msg.WithMessageSource(SentinelSources.Internal);
        await context.YieldOutputAsync(msg, token);
        await context.SendMessageAsync(new TurnToken(true), cancellationToken: token);
        return msg;
    }
}
