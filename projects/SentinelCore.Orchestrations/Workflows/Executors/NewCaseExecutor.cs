// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         NewCaseExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  112518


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
[YieldsOutput(typeof(string))]
public sealed partial class NewCaseExecutor : SentinelExecutorBase
{
    private readonly ICaseFlowEngine _caseEng;


    /// <summary>
    ///     Initializes a new instance of the <see cref="NewCaseExecutor" /> class.
    /// </summary>
    /// <param name="caseEng">The case flow engine for case lifecycle operations.</param>
    /// <param name="reporter">The system reporter for logging.</param>
    public NewCaseExecutor(ICaseFlowEngine caseEng, ISystemReporter reporter) : base("CreateNewCase", reporter, ExecutorOutputPolicy.CreateExplicitYieldsOnly())
    {
        _caseEng = caseEng ?? throw new ArgumentNullException(nameof(caseEng));
    }


    /// <summary>
    ///     Handles the creation of a new case from a signal. Tracing, reporting, null
    ///     validation, cancellation propagation, and fault fallbacks are owned by the
    ///     <see cref="SentinelExecutorBase" /> envelope.
    /// </summary>
    /// <param name="message">The signal hypothesis to create a case for.</param>
    /// <param name="context">The workflow context providing shared state.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The original hypothesis, passed through after case creation.</returns>
    [MessageHandler]
    public ValueTask<ChatMessage> HandleChatMessageAsync(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        return RunAsync<ChatMessage?, ChatMessage>(message, context, async (ctx, ct) =>
                {
                    // The envelope validated non-null input before invoking this body.
                    ChatMessage inbound = message!;

                    Case? created = await ProcessCaseAsync(inbound, ctx, ct).ConfigureAwait(false);

                    if (created is not null)
                    {
                        Reporter.ReportInfo($"New case generation completed for case ID: {created.Id}.");
                    }

                    // Under the explicit-yields policy the handler result is not auto-yielded:
                    // surface the hypothesis to the UI explicitly, then pass it onward unchanged.
                    await ctx.YieldOutputAsync(inbound, ct).ConfigureAwait(false);

                    return inbound;
                },
            fallback => fallback == FallbackReason.NullInput ? new ChatMessage(ChatRole.Assistant, "No signal was supplied, so no case could be created.") : message!,
            cancellationToken);
    }


    /// <summary>
    ///     Core processing logic: creates a new case and publishes the CaseId to context.
    /// </summary>
    private async ValueTask<Case?> ProcessCaseAsync(ChatMessage message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        Reporter.ReportDebug("New case starting now.");

        Signal sig = new(message.Text, "UIPrompt");

        int caseId = await _caseEng.CreateCaseAsync(sig, cancellationToken).ConfigureAwait(false);
        Reporter.ReportInfo($"Case created with ID: {caseId}.");
        Case? caseFile = await _caseEng.GetCaseByIdAsync(caseId, cancellationToken).ConfigureAwait(false);
        await context.QueueStateUpdateAsync(WorkFlowStateKeys.CASE_ID, caseFile?.Id, "SharedState", cancellationToken).ConfigureAwait(false);

        return caseFile;
    }
}
