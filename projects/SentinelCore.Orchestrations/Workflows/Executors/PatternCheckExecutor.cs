// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         PatternCheckExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using SentinelCore.Contracts.Abstractions;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Executor responsible for performing pattern checks on incoming chat messages.
///    
/// </summary>
/// <param name="reporter">The system reporter for logging.</param>
[YieldsOutput(typeof(ChatMessage))]
[SendsMessage(typeof(ChatMessage))]
public sealed partial class PatternCheckExecutor(ISystemReporter reporter) : Executor<ChatMessage, ChatMessage>("PatternCheckExecutor", declareCrossRunShareable: true)
{
    private readonly ISystemReporter _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));








    /// <summary>
    ///     Handles the pattern check of an incoming message and returns it unchanged so the typed base dispatches it.
    /// </summary>
    /// <param name="message">The input message to process.</param>
    /// <param name="context">The workflow context for shared-state updates and output yielding.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The message to dispatch, unchanged.</returns>
    public override ValueTask<ChatMessage> HandleAsync(ChatMessage message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        _reporter.ReportInfo($"[{Id}] Processing message prompt in Pattern Checker...");

        // Intentionally passing the message through — pattern matching is not yet
        // implemented; this is a check, not a transformation.
        return ValueTask.FromResult(ProcessMessage(message));
    }








    /// <summary>
    ///     Core processing logic: passes the message through to the next executor.
    /// </summary>
    /// <param name="message">The message to pass through.</param>
    /// <returns>The message, unchanged.</returns>
    private ChatMessage ProcessMessage(ChatMessage message)
    {
        _reporter.ReportInfo("Starting pattern check executor");

        return message;
    }
}
