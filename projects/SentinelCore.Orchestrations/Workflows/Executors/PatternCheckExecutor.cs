// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         PatternCheckExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  112518



using SentinelCore.Contracts.Abstractions;
using SentinelCore.Orchestrations.Workflows.Helpers;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Performs a search in pattern memory for similar signals that may have been solved before.
///     Will prepend relevant information that may help initial hypothesis.
/// </summary>
[YieldsOutput(typeof(ChatMessage))]
public sealed partial class PatternCheckExecutor : Executor
{
    private readonly ISystemReporter _reporter;








    /// <summary>
    ///     Initializes a new instance of the <see cref="PatternCheckExecutor" /> class.
    /// </summary>
    /// <param name="reporter">The system reporter for logging.</param>
    public PatternCheckExecutor(ISystemReporter reporter) : base("PatternCheckExecutor", ExecutorOutputPolicy.CreateExplicitYieldsOnly())
    {
        _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
        Name = Id;
    }








    /// <summary>
    ///     Gets the human-readable name of this executor, used in log messages and diagnostics.
    /// </summary>
    public string Name { get; init; }








    /// <summary>
    ///     Creates a fallback result when the executor encounters an error or receives null input.
    /// </summary>
    private ChatMessage CreateFallbackResult() => new(ChatRole.Assistant, "Pattern check could not be performed.");








    /// <summary>
    ///     Handles the pattern check of an incoming message.
    ///     Provides uniform cross-cutting concerns: logging, null validation,
    ///     cooperative cancellation propagation, and structured error handling.
    /// </summary>
    /// <param name="message">The input message to process.</param>
    /// <param name="context">The workflow context for shared-state updates and output yielding.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The message, passed through unchanged (pattern check, not transformation).</returns>
    [MessageHandler]
    public async ValueTask<ChatMessage> HandleChatMessageAsync(ChatMessage message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        ExecutorActivity.Begin(Name);
        using ExecutorActivity.Scope handleActivity = ExecutorActivity.Handle(Name);

        // --- Status: Executor start ---
        _reporter.ReportInfo($"[{Name}] Starting execution. Input type: {typeof(DetectionBoolResult).Name} ");

        // --- Null validation ---
        if (message.Text is null)
        {
            ChatMessage ret = new(ChatRole.Assistant, $"[{Name}] Input decision was null. Returning fallback {nameof(ChatMessage)}.");
            _reporter.ReportError($"[{Name}] Input decision was null. Returning fallback {nameof(ChatMessage)}.");
            await context.YieldOutputAsync(ret, cancellationToken).ConfigureAwait(false);
            return ret;
        }

        ChatMessage prompt = message;





        try
        {
            // --- Status: Begin processing ---
            _reporter.ReportInfo($"[{Name}] Processing message prompt in Pattern Checker...");

            ChatMessage result = await ProcessMessageAsync(prompt, context, cancellationToken).ConfigureAwait(false);

            if (result is null)
            {
                _reporter.ReportError($"[{Name}] ProcessMessageAsync returned null. Using fallback {nameof(ChatMessage)}.");
                result = CreateFallbackResult();
            }

            // --- Status: Final output ---
            _reporter.ReportInfo($"[{Name}] Completed successfully. Output type: {nameof(ChatMessage)}");

            return result;
        }
        catch (OperationCanceledException)
        {
            // Cooperative cancellation must propagate — never swallow it.
            _reporter.ReportInfo($"[{Name}] Execution canceled.");
            throw;
        }
        catch (Exception ex)
        {
            // --- Robust error handling ---
            _reporter.ReportError($"[{Name}] Exception: {ex.Message}", ex);

            await context.YieldOutputAsync(new ChatMessage(ChatRole.Assistant, $"⚠️ An internal error occurred in {Name}: {ex.Message}"), cancellationToken).ConfigureAwait(false);

            _reporter.ReportInfo($"[{Name}] Returning fallback {nameof(ChatMessage)} due to error.");

            return CreateFallbackResult();
        }
    }








    /// <summary>
    ///     Core processing logic: saves the initial message to context and passes it through.
    ///     Intentionally passes the message through — this is a check, not a transformation.
    ///     Pattern matching is not yet implemented.
    /// </summary>
    private async ValueTask<ChatMessage> ProcessMessageAsync(ChatMessage message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        _reporter.ReportInfo("Starting pattern check executor");




        //Intentionally passing the message through — This will be implemented when the pattern memory tables have valid data to search through. For now, we just yield the message as is.
        return message;
    }
}
