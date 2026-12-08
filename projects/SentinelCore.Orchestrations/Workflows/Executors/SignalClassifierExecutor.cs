// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         SignalClassifierExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.CaseFlowEngine.Lifecycle;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.CaseFlow;
using SentinelCore.Orchestrations.Contracts;




namespace SentinelCore.Orchestrations.Workflows.Executors;





[SendsMessage(typeof(ChatMessage))]
[SendsMessage(typeof(InvestigationObjective))]
public sealed partial class SignalClassifierExecutor : Executor
{
    private readonly ISystemReporter _reporter;
    private readonly AIAgent _classifier;
    private readonly ICaseFlowEngine _engine;








    /// <summary>
    /// Initializes a new instance of the <see cref="SignalClassifierExecutor"/> class.
    /// </summary>
    /// <param name="agent">The AI agent responsible for signal classification.</param>
    /// <param name="reporter">The system reporter used for logging and event publishing.</param>
    /// <param name="engine">The case flow engine that manages the lifecycle of case flows.</param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="agent"/>, <paramref name="reporter"/>, or <paramref name="engine"/> is <see langword="null" />.
    /// </exception>
    public SignalClassifierExecutor(AIAgent agent, ISystemReporter reporter, ICaseFlowEngine engine) : base("SignalClassifierExecutor")
    {
        _classifier = agent;
        _reporter = reporter;
        _engine = engine;
    }








    /// <summary>
    ///     Classifies the signal carried by the request and emits the investigation objective.
    /// </summary>
    /// <param name="context">The workflow context for yielding and messaging.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>
    ///     The objective sent to the investigation team, or <see langword="null" /> when classification was
    ///     rejected and the branch halted.
    /// </returns>
    [MessageHandler]
    public async ValueTask GenerateInvestigationObjectiveAsync(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken)
    {

        int caseId = await _engine.CreateCaseAsync(new Signal(message.Text, "UIPrompt"), cancellationToken).ConfigureAwait(false);

        if (caseId is not > 0)
        {
            _reporter.ReportError("Failed to create a new case.");
            return;
        }

        _reporter.ReportInfo($"New case generation completed for case ID: {caseId}.");




        AgentRunOptions options = new AgentRunOptions { AllowBackgroundResponses = null, AdditionalProperties = null, ResponseFormat = ChatResponseFormatJson.ForJsonSchema<InvestigationObjective>(null, "InvestigationObjective") };

        AgentResponse<InvestigationObjective> result = await _classifier.RunAsync<InvestigationObjective>(message, null, null, options, cancellationToken).ConfigureAwait(false);

        if (result is { Result: null })
        {
            _reporter.ReportError("Classification did not produce a valid InvestigationObjective.");
        }
        InvestigationObjective xfer = result.Result;
        xfer.CaseID = caseId.ToString();


        await context.SendMessageAsync(xfer, cancellationToken).AsTask().WaitAsync(cancellationToken).ConfigureAwait(false);


    }
}




