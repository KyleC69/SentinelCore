// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         EscalatedExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.CaseFlowEngine.Lifecycle;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Cfe;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Handles the EscalateToHumanOperator branch. Case advancement to
///     <see cref="CaseStatus.Escalated" /> and the user-visible escalation notice are still
///     pending implementation; today the branch acts as a terminal sink so the run ends
///     visibly instead of silently.
/// </summary>
[YieldsOutput(typeof(ChatMessage))]
internal sealed partial class EscalatedExecutor : SentinelExecutorBase
{



    /// <summary>
    ///     Initializes a new instance of the <see cref="EscalatedExecutor" /> class.
    /// </summary>
    /// <param name="caseFlowEngine">
    ///     The case flow engine used to advance the case lifecycle; reserved for the pending
    ///     escalation flow.
    /// </param>
    /// <param name="reporter">The system reporter for logging.</param>
    public EscalatedExecutor(ICaseFlowEngine caseFlowEngine, ISystemReporter reporter) : base("EscalatedExecutor", reporter, ExecutorOutputPolicy.CreateExplicitYieldsOnly())
    {
        // The engine is reserved for the pending escalation advancement; the stub handler
        // acts as a terminal sink today.
    }








    /// <summary>
    ///     Handles the escalation of a signal to a human operator.
    ///     Provides uniform cross-cutting concerns: logging, null validation,
    ///     cooperative cancellation propagation, and structured error handling.
    /// </summary>
    /// <param name="message">The classified signal hypothesis.</param>
    /// <param name="context">The workflow context providing shared state and yielding.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The hypothesis, passed through unchanged.</returns>
    [MessageHandler]
    public ValueTask HandleChatMessageAsync(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        // The envelope owns identity, reporting, tracing, null validation, cancellation
        // propagation, and fault handling. The pending escalation behavior is expressed
        // here as an empty body until the flow is wired.
        return this.RunAsync<ChatMessage?>(message, context, static (_, _) => default, cancellationToken);
    }
}