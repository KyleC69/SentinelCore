// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         PersistEvidence.cs
// Author: Kyle L. Crowder
// Build Num:  112518



using SentinelCore.Contracts.Abstractions;




namespace SentinelCore.Orchestrations.Workflows.Executors;





// TODO: Implement saving the findings to database — stub for now
/// <summary>
///     Executor that persists evidence to the database.
///     Stub — not yet implemented.
/// </summary>
/// <remarks>
///     Consumes and returns <see cref="ChatMessage" />: the producer (<see cref="SubWorkflowExecutor" />) emits the
///     synthesized evidence report as a chat message, and MAF silently drops a message whose type no handler on the
///     target executor accepts — a <see cref="string" /> handler would never run.
/// </remarks>
[YieldsOutput(typeof(ChatMessage))]
public sealed partial class PersistEvidence : Executor
{
    private readonly ISystemReporter _reporter;








    /// <summary>
    ///     Initializes a new instance of the <see cref="PersistEvidence" /> class.
    /// </summary>
    /// <param name="reporter">The system reporter for logging.</param>
    public PersistEvidence(ISystemReporter reporter) : base("PersistEvidence", ExecutorOutputPolicy.CreateExplicitYieldsOnly())
    {
        _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
        Name = Id;

        ExecutorActivity.Begin(Name);

    }








    /// <summary>
    ///     Gets the human-readable name of this executor, used in log messages and diagnostics.
    /// </summary>
    public string Name { get; init; }








    /// <summary>
    ///     Handles evidence persistence.
    /// </summary>
    /// <param name="message">The synthesized evidence report produced by the sub-workflow.</param>
    /// <param name="context">The workflow context for shared-state updates and output yielding.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The input message, passed through unchanged (stub).</returns>
    [MessageHandler]
    public async ValueTask<ChatMessage> HandleChatMessageAsync(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {

        using ExecutorActivity.Scope handleActivity = ExecutorActivity.Handle(Name);

        if (message is null)
        {
            _reporter.ReportError($"[{Name}] Input message was null. Returning fallback {nameof(ChatMessage)}.");
            ChatMessage fallback = new(ChatRole.Assistant, $"[{Name}] Input message was null. Returning fallback {nameof(ChatMessage)}.");
            await context.YieldOutputAsync(fallback, cancellationToken).ConfigureAwait(false);
            return fallback;
        }

        // TODO: Implement evidence persistence logic
        _reporter.ReportInfo($"[{Name}] PersistEvidence stub — passing through.");
        return message;
    }
}
