// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         SignalClassifierExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  121202



using System.Text.Json;

using SentinelCore.CaseFlowEngine.Lifecycle;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.CaseFlow;
using SentinelCore.Orchestrations.Contracts;
using SentinelCore.Orchestrations.Workflows;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Turns a signal into an investigation objective: creates the case, classifies the signal against the
///     objective schema, and dispatches the case-bound objective to the investigation team.
/// </summary>
/// <param name="agent">The AI agent responsible for signal classification.</param>
/// <param name="reporter">The system reporter used for logging and event publishing.</param>
/// <param name="engine">The case flow engine that manages the lifecycle of case flows.</param>
/// <exception cref="ArgumentNullException">
///     Thrown when <paramref name="agent" />, <paramref name="reporter" />, or <paramref name="engine" /> is
///     <see langword="null" />.
/// </exception>
[YieldsOutput(typeof(ChatMessage))]
public sealed partial class SignalClassifierExecutor(AIAgent agent, ISystemReporter reporter, ICaseFlowEngine engine) : Executor<ChatMessage, ChatMessage>("SignalClassifierExecutor")
{
    private readonly AIAgent _classifier = agent ?? throw new ArgumentNullException(nameof(agent));
    private readonly ICaseFlowEngine _engine = engine ?? throw new ArgumentNullException(nameof(engine));
    private readonly ISystemReporter _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));








    /// <summary>
    ///     Classifies the signal carried by the request and returns the investigation objective so the typed base
    ///     dispatches it to the investigation team.
    /// </summary>
    /// <param name="message">The signal message to classify.</param>
    /// <param name="context">The workflow context for yielding and messaging.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>
    ///     The objective handed to the investigation team, or <see langword="null" /> when case creation failed and
    ///     nothing may be dispatched.
    /// </returns>
    public override async ValueTask<ChatMessage> HandleAsync(ChatMessage message, IWorkflowContext context, CancellationToken cancellationToken)
    {

        int caseId = await _engine.CreateCaseAsync(new Signal(message.Text, "UIPrompt"), cancellationToken).ConfigureAwait(false);

        if (caseId is not > 0)
        {
            _reporter.ReportError("Failed to create a new case.");
            return null!;
        }

        _reporter.ReportInfo($"New case generation completed for case ID: {caseId}.");

        // Make the case id available to downstream executors through shared workflow state.
        await context.QueueStateUpdateAsync(WorkFlowStateKeys.CASE_ID, caseId, "SharedState", cancellationToken).ConfigureAwait(false);

        AgentRunOptions options = new() { AllowBackgroundResponses = null, AdditionalProperties = null, ResponseFormat = ChatResponseFormatJson.ForJsonSchema<InvestigationObjective>(null, "InvestigationObjective") };

        AgentResponse<InvestigationObjective> result = await _classifier.RunAsync<InvestigationObjective>(message, null, null, options, cancellationToken).ConfigureAwait(false);

        if (result is { Result: null })
        {
            _reporter.ReportError("Classification did not produce a valid InvestigationObjective.");
        }

        // Add caseID and InvestigationObjective to the output message for the next step in the workflow
        InvestigationObjective xfer = result.Result;
        xfer.CaseID = caseId.ToString();
        //Wrap the InvestigationObjective in a ChatMessage for output
        ChatMessage msg = new(ChatRole.User, JsonSerializer.Serialize(xfer));
        // Yield the output message to the workflow context
        await context.YieldOutputAsync(msg, cancellationToken).AsTask().ConfigureAwait(false);

        return msg;
    }
}
