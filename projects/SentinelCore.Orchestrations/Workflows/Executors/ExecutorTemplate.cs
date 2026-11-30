// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ExecutorTemplate.cs
// Author: Kyle L. Crowder
// Build Num:  112518



// ==============================================================================
// EXECUTOR CONVENTION TEMPLATE
// ==============================================================================
// This file is a REFERENCE TEMPLATE — do NOT instantiate it directly.
// Copy the pattern into a new executor file and replace TIn/TOut with your
// actual message types, then implement ProcessMessageAsync with domain logic.
//
// MANDATORY CONVENTION (every executor in this folder follows this shape):
//
//   1. Class extends Executor (non-generic, no type params).
//   2. [YieldsOutput(typeof(TOut))] on the class for compile-time type validation.
//   3. [MessageHandler] on the handler method (NOT override).
//   4. Handler method named Handle{TIn}Async (e.g., HandleChatMessageAsync).
//   5. partial keyword on the class (required by MAF source generator).
//   6. Conventional constructor (not primary constructor) — primary constructors
//      cause issues with the MAF source generator.
//   7. HandleAsync structure MUST contain:
//      a. Start/completion logging via ISystemReporter
//      b. Null input validation with fallback return
//      c. OperationCanceledException propagation (never swallow)
//      d. Generic catch with ISystemReporter.ReportError + user-visible message
//      e. Fallback return on error (never throw past the executor boundary)
//   8. Domain logic lives in a private ProcessMessageAsync method.
//   9. ISystemReporter is the ONLY output channel — never Console.WriteLine.
//  10. Use ConfigureAwait(false) on all awaits.
//  11. Name property set from the executor Id string for logging.
//  12. Emit progress markers at phase transitions via ExecutorProgress.EmitAsync (MAF AddEventAsync),
//       so a stalled run's event history names the exact executor phase. Markers carry phase text only —
//       never prompts or payloads.
//  13. Bound every agent invocation with .WaitAsync(WorkflowBase.AgentCallTimeout, cancellationToken);
//       add a TimeoutException catch that reports the hung agent call and returns the fallback.
//  14. Executor spans: start every handler with
//       ExecutorActivity.Begin(Name);
//       using ExecutorActivity.Scope handleActivity = ExecutorActivity.Handle(Name);
//       The scope emits <Name>.end on disposal, so the .end span is recorded on every exit path —
//       no manual .end calls. Spans land in the SentinelCore.Executors activity source.
// ==============================================================================



using SentinelCore.Contracts.Abstractions;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     A reusable, production-grade MAF executor template.
///     Key features:
///     - Strong typing: validates input at runtime to prevent silent routing failures.
///     - Robust error handling: catches and logs all exceptions, including cooperative cancellation.
///     - Deterministic logging: emits start, progress, and completion markers for workflow tracing.
///     - Final response pattern: guarantees a well-formed TOut even under failure conditions.
///     - Context-safe: uses IWorkflowContext for shared-state updates and output yielding.
///     - Compile-time validation: [YieldsOutput] ensures the workflow graph type-checks.
///     Replace TIn and TOut with your actual message types.
/// </summary>
[YieldsOutput(typeof(ChatMessage))] // ← MANDATORY: declare output type for compile-time validation
public sealed partial class ExecutorTemplate : Executor
{
    private readonly ISystemReporter _reporter;








    /// <summary>
    ///     Initializes a new instance of the <see cref="ExecutorTemplate" /> class.
    /// </summary>
    /// <param name="reporter">The system reporter for logging and event publishing.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="reporter" /> is <c>null</c>.</exception>
    public ExecutorTemplate(ISystemReporter reporter) : base("ExecutorTemplate")
    {
        _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
        Name = Id;
    }








    /// <summary>
    ///     Gets the human-readable name of this executor, used in log messages and diagnostics.
    /// </summary>
    public string Name { get; init; }








    /// <summary>
    ///     Main executor entry point called by the MAF dispatcher.
    ///     Provides uniform cross-cutting concerns: logging, null validation,
    ///     cooperative cancellation propagation, and structured error handling.
    /// </summary>
    /// <param name="message">The input message to process.</param>
    /// <param name="context">The workflow context for shared-state updates and output yielding.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The result of processing, or a fallback value on error.</returns>
    [MessageHandler]
    public async ValueTask<ChatMessage?> HandleChatMessageAsync(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        ExecutorActivity.Begin(Name);
        using ExecutorActivity.Scope handleActivity = ExecutorActivity.Handle(Name);

        // --- Status: Executor start ---
        _reporter.ReportInfo($"[{Name}] Starting execution. Input type: {typeof(ChatMessage).Name}");

        // Send a user-visible message back to the UI
        await context.YieldOutputAsync(new ChatMessage(ChatRole.Assistant, $"Processing your request in {Name}..."), cancellationToken).ConfigureAwait(false);

        // --- Null validation ---
        if (message is null)
        {
            _reporter.ReportError($"[{Name}] Input message was null. Returning fallback {nameof(ChatMessage)}.");
            await context.YieldOutputAsync(new ChatMessage(ChatRole.Assistant, $"[{Name}] Input message was null. Returning fallback {nameof(ChatMessage)}."), cancellationToken).ConfigureAwait(false);
        }

        try
        {
            // --- Status: Begin processing ---
            _reporter.ReportInfo($"[{Name}] Processing message...");

            // --- Core logic ---
            if (!ReferenceEquals(message, null))
            {
                ChatMessage result = await ProcessMessageAsync(message, context, cancellationToken).ConfigureAwait(false);

                // --- Status: Final output ---
                _reporter.ReportInfo($"[{Name}] Completed successfully. Output type: {nameof(ChatMessage)}");

                return result;
            }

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

            // Yield a user-visible message
            await context.YieldOutputAsync(new ChatMessage(ChatRole.Assistant, $"⚠️ An internal error occurred in {Name}: {ex.Message}"), cancellationToken).ConfigureAwait(false);

            // --- Status: fallback output ---
            _reporter.ReportInfo($"[{Name}] Returning fallback {nameof(ChatMessage)} due to error.");
            return new(ChatRole.Assistant, $"⚠️ An internal error occurred in {Name}: {ex.Message}");
        }

        return default;
    }








    /// <summary>
    ///     Core processing logic for the executor.
    ///     Replace this method with your actual domain logic.
    /// </summary>
    private async ValueTask<ChatMessage> ProcessMessageAsync(ChatMessage message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        // Example placeholder logic:
        await Task.Delay(10, cancellationToken).ConfigureAwait(false);

        // Always return a valid result instance.
        return message;
    }
}
