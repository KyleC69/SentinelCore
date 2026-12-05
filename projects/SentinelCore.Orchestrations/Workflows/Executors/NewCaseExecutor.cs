// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         NewCaseExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.CaseFlowEngine.Lifecycle;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.CaseFlow;
using SentinelCore.Contracts.Contracts;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     NON-Agent executor that starts a new case and publishes the CaseId to the context
///     for other executors and to UI/loggers. As a case moves through the pipeline, the
///     non-agent executors build onto the case currently being investigated.
///     Each step is focused, clean, and deliberate — clear separation enforced.
/// </summary>
[YieldsOutput(typeof(ChatMessage))]
[SendsMessage(typeof(ClassificationRequest))]
public sealed partial class NewCaseExecutor : SentinelExecutorBase
{
    private readonly ICaseFlowEngine _caseEng;








    /// <summary>
    ///     Initializes a new instance of the <see cref="NewCaseExecutor" /> class.
    /// </summary>
    /// <param name="caseEng">The case flow engine for case lifecycle operations.</param>
    /// <param name="reporter">The system reporter for logging.</param>
    public NewCaseExecutor(ICaseFlowEngine caseEng, ISystemReporter reporter) : base("CreateNewCase", reporter, ExecutorOutputPolicy.CreateExplicitEgress())
    {
        _caseEng = caseEng ?? throw new ArgumentNullException(nameof(caseEng));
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
    [MessageHandler]
    public async ValueTask HandleChatMessageAsync(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        await this.RunAsync<ChatMessage?, ClassificationRequest>(message, context, async (ctx, ct) =>
        {
            // The envelope validated non-null input before invoking this body.
            ChatMessage inbound = message!;

            int? created = await ProcessCaseAsync(inbound, ct).ConfigureAwait(false);

            if (created is not { } caseId)
            {
                return StepOutcome<ClassificationRequest>.Halt("⚠️ The case could not be created, so the signal was not classified.");
            }

            Reporter.ReportInfo($"New case generation completed for case ID: {caseId}.");

            // A status line is operator information, so it is yielded, never sent along the edge.
            string status = $"New case created with ID: {caseId}.";

            // Exactly one routable payload leaves this executor: the typed classification handoff.
            return StepOutcome<ClassificationRequest>.Continue(new ClassificationRequest(inbound, caseId), status);
        }, "⚠️ The case could not be created, so the signal was not classified.", cancellationToken).ConfigureAwait(false);
    }








    /// <summary>
    ///     Core processing logic: creates a new case and publishes the case id to shared state.
    /// </summary>
    /// <param name="message">The signal that opens the case.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The assigned case id, or <see langword="null" /> when creation produced no case.</returns>
    private async ValueTask<int?> ProcessCaseAsync(ChatMessage message, CancellationToken cancellationToken)
    {
        Reporter.ReportDebug("New case starting now.");

        Signal sig = new(message.Text, "UIPrompt");

        // The engine assigns the identifier; no read-back is needed to publish it.
        int caseId = await _caseEng.CreateCaseAsync(sig, cancellationToken).ConfigureAwait(false);
        Reporter.ReportInfo($"Case created with ID: {caseId}.");

        return caseId;
    }
}
