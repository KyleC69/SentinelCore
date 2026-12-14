// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         NewCaseExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  121311



using SentinelCore.CaseFlowEngine.Contracts;
using SentinelCore.CaseFlowEngine.Lifecycle;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     NON-Agent executor that starts a new case and publishes the CaseId to the context
///     for other executors and to UI/loggers. As a case moves through the pipeline, the
///     non-agent executors build onto the case currently being investigated.
///     Each step is focused, clean, and deliberate — clear separation enforced.
/// </summary>
[YieldsOutput(typeof(ChatMessage))]
[SendsMessage(typeof(ChatMessage))]
public sealed partial class NewCaseExecutor : Executor<ChatMessage, ChatMessage>
{
    private readonly ICaseDataGateway _caseEng;
    private readonly ICaseFlowEngine _engine;
    private readonly ISystemReporter _reporter;








    /// <summary>
    ///     Initializes a new instance of the <see cref="NewCaseExecutor" /> class.
    /// </summary>
    /// <param name="caseEng">The case flow engine for case lifecycle operations.</param>
    /// <param name="reporter">The system reporter for logging.</param>
    public NewCaseExecutor(ICaseDataGateway caseEng, ISystemReporter reporter, ICaseFlowEngine engine) : base("CreateNewCase")
    {
        _caseEng = caseEng ?? throw new ArgumentNullException(nameof(caseEng));
        _reporter = reporter;
        _engine = engine;
    }








    /// <summary>
    ///     Handles the creation of a new case from a signal. Tracing, reporting, null validation,
    ///     cancellation propagation, and fault handling are owned by the
    ///     <see cref="SentinelExecutorBase" /> envelope.
    /// </summary>
    /// <param name="message">The signal hypothesis to create a case for.</param>
    /// <param name="context">The workflow context providing shared state.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>
    ///     The classified signal handoff, or <see langword="null" /> when the case could not be created. The
    ///     status line is yielded to the operator and is never routed.
    /// </returns>
    public override async ValueTask<ChatMessage> HandleAsync(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {


        int caseId = await _engine.CreateCaseAsync(new Signal(message.Text, "UIPrompt"), cancellationToken).ConfigureAwait(false);

        if (caseId is not > 0)
        {
            _reporter.ReportError("Failed to create a new case.");
        }

        _reporter.ReportInfo($"New case generation completed for case ID: {caseId}.");

        await context.QueueStateUpdateAsync<int>(WorkFlowStateKeys.CASE_ID, caseId, "SharedState", cancellationToken);




        await context.YieldOutputAsync(message, cancellationToken).ConfigureAwait(false);

        return message;
    }
}
