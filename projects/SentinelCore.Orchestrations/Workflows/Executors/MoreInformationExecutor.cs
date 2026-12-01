// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         MoreInformationExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  112518


using SentinelCore.CaseFlowEngine.Lifecycle;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Cfe;


namespace SentinelCore.Orchestrations.Workflows.Executors;


/// <summary>
///     Handles the MoreInformationRequired branch: advances the case (if any) to Needs to add logic
///     <see cref="CaseStatus.AwaitingInput" /> and yields a user-visible request for
///     additional information. The hypothesis is passed through to the next executor.
/// </summary>
[YieldsOutput(typeof(ChatMessage))]
public sealed partial class MoreInformationExecutor : SentinelExecutorBase
{
    private readonly ICaseFlowEngine _caseFlowEngine;


    /// <summary>
    ///     Initializes a new instance of the <see cref="MoreInformationExecutor" /> class.
    /// </summary>
    /// <param name="caseFlowEngine">The case flow engine used to advance the case lifecycle.</param>
    /// <param name="reporter">The system reporter for logging.</param>
    public MoreInformationExecutor(ICaseFlowEngine caseFlowEngine, ISystemReporter reporter) : base("MoreInformationStep", reporter)
    {
        _caseFlowEngine = caseFlowEngine ?? throw new ArgumentNullException(nameof(caseFlowEngine));
    }


    /// <summary>
    ///     Handles the request for more information by advancing the case and yielding a user-visible notice.
    ///     Tracing, reporting, null validation, cancellation propagation, and fault
    ///     fallbacks are owned by the <see cref="SentinelExecutorBase" /> envelope.
    /// </summary>
    /// <param name="message">The classified signal hypothesis.</param>
    /// <param name="context">The workflow context providing shared state and yielding.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The hypothesis, passed through unchanged.</returns>
    [MessageHandler]
    public ValueTask HandleChatMessageAsync(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        return RunAsync<ChatMessage?>(message, context, async (ctx, ct) =>
                {
                    // The envelope validated non-null input before invoking this body.
                    await ProcessMessageAsync(message!, ctx, ct).ConfigureAwait(false);
                },
            cancellationToken);
    }


    /// <summary>
    ///     Core processing logic: advances the case to AwaitingInput and yields a request for more information.
    /// </summary>
    private async ValueTask ProcessMessageAsync(ChatMessage _, IWorkflowContext context, CancellationToken cancellationToken)
    {
        Reporter.ReportInfo("More information required — advancing case to AwaitingInput where applicable.");

        int? caseId = await context.ReadStateAsync<int?>(WorkFlowStateKeys.CASE_ID, "SharedState", cancellationToken).ConfigureAwait(false);
        if (caseId is { } id)
        {
            try
            {
                await _caseFlowEngine.AdvanceCaseAsync(id, CaseStatus.AwaitingInput, cancellationToken).ConfigureAwait(false);
                Reporter.ReportInfo($"Case {id} advanced to AwaitingInput.");
            }
            catch (Exception ex)
            {
                // The case lifecycle transition failed — report it, but the user-facing
                // information request must still be delivered.
                Reporter.ReportError($"Failed to advance case {id} to AwaitingInput.", ex);
            }
        }
    }
}
