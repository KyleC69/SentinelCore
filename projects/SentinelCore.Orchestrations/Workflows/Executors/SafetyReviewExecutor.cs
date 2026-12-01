// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         SafetyReviewExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  112518



using SentinelCore.Contracts.Abstractions;
using SentinelCore.Orchestrations.Workflows.Helpers;



namespace SentinelCore.Orchestrations.Workflows.Executors;



/// <summary>
///     Conditional review branch: holds a prompt flagged by the safety gate for manual
///     review, keeps the run visibly alive, and passes the prompt through unchanged until
///     the actual review flow is implemented.
/// </summary>
[YieldsOutput(typeof(ChatMessage))] // ← MANDATORY: declare output type for compile-time validation
public sealed partial class SafetyReviewExecutor : SentinelExecutorBase
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="SafetyReviewExecutor" /> class.
    /// </summary>
    /// <param name="reporter">The system reporter for logging and event publishing.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="reporter" /> is <c>null</c>.</exception>
    public SafetyReviewExecutor(ISystemReporter reporter) : base("SafetyReviewExecutor", reporter, ExecutorOutputPolicy.CreateExplicitYieldsOnly())
    {
    }

    /// <summary>
    ///     Main executor entry point called by the MAF dispatcher. Tracing, reporting,
    ///     null validation, cancellation propagation, and fault fallbacks are owned by
    ///     the <see cref="SentinelExecutorBase" /> envelope.
    /// </summary>
    /// <param name="message">The input message to process.</param>
    /// <param name="context">The workflow context for shared-state updates and output yielding.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The result of processing, or a fallback value on error.</returns>
    [MessageHandler]
    public ValueTask<ChatMessage> HandleChatMessageAsync(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        return RunAsync<ChatMessage?, ChatMessage>(message, context, async (ctx, ct) =>
                {
                    // The envelope validated non-null input before invoking this body.
                    await ctx.YieldOutputAsync(new ChatMessage(ChatRole.Assistant, $"Processing your request in {Id}..."), ct).ConfigureAwait(false);

                    return await ProcessMessageAsync(message!, ctx, ct).ConfigureAwait(false);
                },
            static reason => reason switch
            {
                FallbackReason.NullInput => new ChatMessage(ChatRole.Assistant, "Nothing was supplied to review."),
                FallbackReason.Timeout => new ChatMessage(ChatRole.Assistant, "The review did not complete in its budget and returned a fallback result."),
                _ => new ChatMessage(ChatRole.Assistant, "An error occurred while processing the review request."),
            },
            cancellationToken);
    }

    /// <summary>
    ///     Handles the blocked decision delivered by the safety gate: extracts the original
    ///     prompt from the <see cref="DetectionBoolResult" /> envelope and runs it through
    ///     the review flow. Without this handler MAF silently drops the decision (no
    ///     matching message type), so blocked messages would never reach review.
    /// </summary>
    /// <param name="decision">The blocked decision returned by the safety gate.</param>
    /// <param name="context">The workflow context for shared-state updates and output yielding.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The result of processing the wrapped prompt.</returns>
    [MessageHandler]
    public ValueTask<ChatMessage> HandleSafetyDecisionAsync(DetectionBoolResult decision, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        // Tracing, reporting, null validation, and fallback semantics run in the same
        // envelope as the primary handler; only the message extraction differs.
        return HandleChatMessageAsync(decision.Prompt, context, cancellationToken);
    }

    /// <summary>
    ///     Core processing logic for the review path. Not Yet Implemented: placeholder for
    ///     the actual safety review logic — the prompt passes through unchanged.
    /// </summary>
    private static async ValueTask<ChatMessage> ProcessMessageAsync(ChatMessage message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        await Task.Delay(10, cancellationToken).ConfigureAwait(false);

        return message;
    }
}