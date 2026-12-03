// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         PersistEvidence.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.Contracts.Abstractions;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Persists the synthesized evidence report to the database. Stub: the report passes
///     through unchanged until persistence is implemented.
/// </summary>
/// <remarks>
///     Consumes and returns <see cref="ChatMessage" />: the producer (<see cref="SubWorkflowExecutor" />) emits the
///     synthesized evidence report as a chat message, and MAF silently drops a message whose type no handler on the
///     target executor accepts — a <see cref="string" /> handler would never run.
/// </remarks>
[YieldsOutput(typeof(ChatMessage))]
public sealed partial class PersistEvidence : SentinelExecutorBase
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PersistEvidence" /> class.
    /// </summary>
    /// <param name="reporter">The system reporter for logging.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="reporter" /> is <see langword="null" />.</exception>
    public PersistEvidence(ISystemReporter reporter) : base("PersistEvidence", reporter, ExecutorOutputPolicy.CreateExplicitYieldsOnly())
    {
    }








    /// <summary>
    ///     Handles evidence persistence. Tracing, reporting, null validation, and fallback
    ///     semantics are owned by the <see cref="SentinelExecutorBase" /> envelope; the body
    ///     only implements the persistence behavior (stub: pass-through).
    /// </summary>
    /// <param name="message">The synthesized evidence report produced by the sub-workflow.</param>
    /// <param name="context">The workflow context for shared-state updates and output yielding.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The input message, passed through unchanged (stub).</returns>
    [MessageHandler]
    public ValueTask<ChatMessage> HandleChatMessageAsync(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        return this.RunAsync<ChatMessage?, ChatMessage>(message, context, (_, _) =>
        {
            // TODO: Implement evidence persistence logic
            Reporter.ReportInfo($"[{Id}] PersistEvidence stub — passing through.");
            return new ValueTask<ChatMessage>(message!);
        }, static _ => new ChatMessage(ChatRole.Assistant, "Evidence could not be persisted; the report was not saved."), cancellationToken);
    }
}