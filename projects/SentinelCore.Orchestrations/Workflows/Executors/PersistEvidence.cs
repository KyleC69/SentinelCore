// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         PersistEvidence.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.Contracts.Abstractions;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Terminal evidence sink. Consumes the synthesized evidence report produced by the investigation team
///     and makes it visible to the operator; persistence is the pending implementation behind this seam.
/// </summary>
/// <remarks>
///     The executor accepts <see cref="ChatMessage" /> because that is what
///     <see cref="SubWorkflowExecutor" /> emits; MAF silently drops a message whose type no handler accepts.
///     Egress is the envelope's job, so the report is sent once by the continue outcome and is never also
///     yielded by the body — the double emission this executor previously produced.
/// </remarks>
[YieldsOutput(typeof(ChatMessage))]
[SendsMessage(typeof(ChatMessage))]
public sealed partial class PersistEvidence : SentinelExecutorBase
{

    /// <summary>
    ///     Initializes a new instance of the <see cref="PersistEvidence" /> class.
    /// </summary>
    /// <param name="reporter">The system reporter for logging.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="reporter" /> is <see langword="null" />.</exception>
    public PersistEvidence(ISystemReporter reporter) : base("PersistEvidence", reporter, ExecutorOutputPolicy.CreateExplicitEgress())
    {
    }








    /// <summary>
    ///     Handles evidence persistence. Tracing, reporting, null validation, and egress are owned by the
    ///     <see cref="SentinelExecutorBase" /> envelope; the body only implements the persistence behavior
    ///     (currently a pass-through).
    /// </summary>
    /// <param name="message">The synthesized evidence report produced by the sub-workflow.</param>
    /// <param name="context">The workflow context for shared-state updates.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The input message, passed through unchanged (stub).</returns>
    [MessageHandler]
    public async ValueTask HandleChatMessageAsync(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        await this.RunAsync<ChatMessage?, ChatMessage>(message, context, (_, _) =>
        {
            // The envelope validated non-null input before invoking this body.
            ChatMessage report = message!;

            Reporter.ReportInfo($"[{Id}] PersistEvidence stub — passing the evidence report through.");

            return new ValueTask<StepOutcome<ChatMessage>>(StepOutcome<ChatMessage>.Continue(report));
        }, "⚠️ The evidence report could not be persisted.", cancellationToken).ConfigureAwait(false);
    }




}
