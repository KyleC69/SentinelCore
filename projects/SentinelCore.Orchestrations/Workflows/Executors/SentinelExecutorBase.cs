// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         SentinelExecutorBase.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.Contracts.Abstractions;
using System.Text;

using ChatMessage = Microsoft.Extensions.AI.ChatMessage;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Abstract sentinel base class for every SentinelCore workflow <see cref="Executor" />
///     (MAF: Microsoft Agent Framework). Encodes the executor invariants that were previously
///     duplicated executor-by-executor under the copy-paste template convention:
///     identity, reporting channel, tracing, and the single canonical execution envelope.
/// </summary>
/// <remarks>
///     <para>
///         <b>MAF compatibility.</b> The base derives from the non-generic <see cref="Executor" />
///         and defines <b>no</b> <c>ConfigureProtocol</c> implementation. The MAF source generator
///         emits <c>ConfigureProtocol</c> per leaf class and chains through the inheritance chain
///         only when an intermediate type declares one; with none declared, leaf generation is
///         byte-for-byte the same as under the old copy-paste convention, so the
///         <c>[MessageHandler]</c> / <c>[YieldsOutput]</c> / <c>[SendsMessage]</c> route
///         attributes keep doing their compile-time validation work unchanged.
///     </para>
///     <para>
///         <b>Leaves stay partial, sealed and handler-owning.</b> Derived executors keep the
///         <c>partial</c> keyword (required by the generator), declare their own
///         <c>[MessageHandler]</c> methods, and express variable behavior only — identity,
///         reporting, tracing, and envelope semantics are supplied here.
///     </para>
///     <para>
///         <b>The envelope.</b> Call the result-returning envelope
///         (<c>RunAsync&lt;TInput, TResult&gt;</c>) or the void envelope
///         (<c>RunAsync&lt;TInput&gt;</c>) from inside the handler body. The envelope
///         provides, in order: invocation span (<c>.begin</c>), handler span
///         (<c>.handle</c>, closed by <c>.end</c> on every exit path), start reporting,
///         null-input validation, cooperative cancellation propagation
///         (<see cref="OperationCanceledException" /> is never swallowed), exception reporting,
///         user-visible fallback yield, and terminal fallback result. Handlers never implement
///         any of these concerns themselves.
///     </para>
/// </remarks>
public abstract class SentinelExecutorBase : Executor
{



    /// <summary>
    ///     Initializes a new instance of the <see cref="SentinelExecutorBase" /> class.
    /// </summary>
    /// <param name="id">The unique executor identifier; also the tracing and reporting name.</param>
    /// <param name="reporter">The system reporter for logging and event publishing.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="reporter" /> is <see langword="null" />.</exception>
    protected SentinelExecutorBase(string id, ISystemReporter reporter) : base(id)
    {
        Reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
    }








    /// <summary>
    ///     Initializes a new instance of the <see cref="SentinelExecutorBase" /> class with an
    ///     explicit MAF <see cref="ExecutorOptions" /> policy.
    /// </summary>
    /// <param name="id">The unique executor identifier; also the tracing and reporting name.</param>
    /// <param name="reporter">The system reporter for logging and event publishing.</param>
    /// <param name="options">The executor output policy, e.g. <see cref="ExecutorOutputPolicy.CreateExplicitYieldsOnly" />.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="reporter" /> is <see langword="null" />.</exception>
    protected SentinelExecutorBase(string id, ISystemReporter reporter, ExecutorOptions options) : base(id, options)
    {
        Reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
    }








    /// <summary>User-visible notice yielded when the inbound message is <see langword="null" />.</summary>
    private string NullInputNotice
    {
        get => $"⚠️ {Id} received a null input; nothing was processed.";
    }

    /// <summary>The system reporting channel. Never <see langword="null" /> after construction.</summary>
    protected ISystemReporter Reporter { get; }

    /// <summary>User-visible notice yielded when the handler body exceeds its per-call budget.</summary>
    private string TimeoutNotice
    {
        get => $"⚠️ {Id}: the call timed out; returning a fallback result.";
    }

    /// <summary>Reporter text for a timed-out handler body — a hung call, never a cancellation.</summary>
    private string TimeoutReport
    {
        get => $"[{Id}] The handler did not complete within its {WorkflowBase.AgentCallTimeout.TotalMinutes:0}-minute per-call budget (hung call).";
    }








    /// <summary>User-visible notice yielded when the handler body faults with an unexpected exception.</summary>
    private string FaultNotice(Exception exception) => $"⚠️ An internal error occurred in {Id}: {exception.Message}";








    /// <summary>
    ///     Handles a null input uniformly: reports why the run halts, yields the canonical
    ///     null-input notice, and returns the caller's fallback value. This is the single
    ///     place the null-input invariant is expressed for both envelope variants.
    /// </summary>
    private async ValueTask<TResult> NullInputFallbackAsync<TResult>(IWorkflowContext context, Func<FallbackReason, TResult> createFallback, CancellationToken cancellationToken)
    {
        Reporter.ReportError($"[{Id}] Input message was null. Halting without domain processing.");
        await YieldErrorNoticeAsync(context, NullInputNotice, cancellationToken).ConfigureAwait(false);

        return createFallback(FallbackReason.NullInput);
    }








    /// <summary>
    ///     Reports terminal completion once per successful handler body, naming the output type
    ///     when the body produced one (void handlers produce no result).
    /// </summary>
    /// <param name="result">The body's result, or <see langword="null" /> when the handler produced none.</param>
    private void ReportCompleted(object? result) => Reporter.ReportInfo(result is null ? $"[{Id}] Completed successfully." : $"[{Id}] Completed successfully. Output type: {result.GetType().Name}.");

    /// <summary>
    ///     Builds the structured fault record: what failed, where, with which exception. The file
    ///     log renders only the report message, so the stack trace is embedded here to reach it;
    ///     the exception object still rides alongside for publishers that render exceptions.
    /// </summary>
    /// <param name="ex">The exception that ended the handler body.</param>
    /// <returns>The multi-line fault record.</returns>
    private string BuildFaultReport(Exception ex)
    {
        StringBuilder fault = new();
        fault.AppendLine("[CRITICAL WORKFLOW ERROR]");
        fault.AppendLine($"Failed at {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}: executor [{Id}] faulted before completion.");
        fault.AppendLine($"Exception Type: {ex.GetType().FullName}");
        fault.AppendLine($"Message: {ex.Message}");
        fault.AppendLine($"Stack Trace: {ex.StackTrace ?? "unavailable"}");
        return fault.ToString();
    }








    /// <summary>
    ///     The handler execution envelope. Wraps one handler invocation with the full canonical
    ///     executor scaffolding and delegates the body to <paramref name="handlerBody" />.
    /// </summary>
    /// <typeparam name="TInput">The handler's input message type.</typeparam>
    /// <typeparam name="TResult">The handler's result type.</typeparam>
    /// <param name="input">The inbound message or <see langword="null" />.</param>
    /// <param name="context">The workflow context for yielding and shared-state access.</param>
    /// <param name="handlerBody">The executor's variable behavior; invoked only for non-null input.</param>
    /// <param name="createFallback">
    ///     Produces the terminal result returned when input is null or the body faults.
    ///     The user-visible error notice is yielded by the envelope; this factory only
    ///     produces the in-graph return value.
    /// </param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The body's result, or the fallback result on null input or fault.</returns>
    /// <remarks>
    ///     <see cref="TimeoutException" /> and <see cref="OperationCanceledException" /> are treated
    ///     distinctly: cancellation propagates, agent-call timeouts surface as reported
    ///     fallbacks so the run stays alive and visible.
    /// </remarks>
    protected async ValueTask<TResult> RunAsync<TInput, TResult>(TInput? input, IWorkflowContext context, Func<IWorkflowContext, CancellationToken, ValueTask<TResult>> handlerBody, Func<FallbackReason, TResult> createFallback, CancellationToken cancellationToken)
    {
        ExecutorActivity.Begin(Id);
        using ExecutorActivity.Scope handleActivity = ExecutorActivity.Handle(Id);

        Reporter.ReportInfo($"[{Id}] Starting execution. Input type: {input?.GetType().Name ?? "null"}.");

        // --- Null validation: fail-safe before any domain logic runs ---
        if (input is null)
        {
            return await NullInputFallbackAsync(context, createFallback, cancellationToken).ConfigureAwait(false);
        }

        try
        {
            TResult result = await handlerBody(context, cancellationToken).ConfigureAwait(false);

            ReportCompleted(result);

            return result;
        }
        catch (TimeoutException timeoutEx)
        {
            // The per-call agent budget expired — a hung agent call, not a cancellation.
            // Report it and return the fallback so the run stays alive and visible.
            Reporter.ReportError(TimeoutReport, timeoutEx);
            await YieldErrorNoticeAsync(context, TimeoutNotice, cancellationToken).ConfigureAwait(false);
            return createFallback(FallbackReason.Timeout);
        }
        catch (OperationCanceledException)
        {
            // Cooperative cancellation must propagate — never swallow it.
            Reporter.ReportInfo($"[{Id}] Execution canceled.");
            throw;
        }
        catch (Exception ex)
        {
            Reporter.ReportError(BuildFaultReport(ex), ex);
            await YieldErrorNoticeAsync(context, FaultNotice(ex), cancellationToken).ConfigureAwait(false);
            return createFallback(FallbackReason.Fault);
        }
    }








    /// <summary>
    ///     Void-result variant of the handler execution envelope for handlers that produce no
    ///     in-graph return value. Delegates to the result-returning envelope with a discarded
    ///     fallback so every scaffolding invariant is implemented exactly once.
    /// </summary>
    /// <typeparam name="TInput">The handler's input message type.</typeparam>
    /// <param name="input">The inbound message or <see langword="null" />.</param>
    /// <param name="context">The workflow context for yielding and shared-state access.</param>
    /// <param name="handlerBody">The executor's variable behavior; invoked only for non-null input.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    protected async ValueTask RunAsync<TInput>(TInput? input, IWorkflowContext context, Func<IWorkflowContext, CancellationToken, ValueTask> handlerBody, CancellationToken cancellationToken)
    {
        await RunAsync<TInput, object?>(input, context, async (ctx, ct) =>
                {
                    await handlerBody(ctx, ct).ConfigureAwait(false);
                    return null!;
                }, static _ => null!, cancellationToken)
                .ConfigureAwait(false);
    }








    /// <summary>
    ///     Yields a single user-visible error notice through the explicit-yield channel.
    ///     Yield failure never fails the handler: reporting already captured the underlying error.
    /// </summary>
    private async ValueTask YieldErrorNoticeAsync(IWorkflowContext context, string notice, CancellationToken cancellationToken)
    {
        try
        {
            await context.YieldOutputAsync(new ChatMessage(ChatRole.Assistant, notice), cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Real cancellation propagates to the handler's cancellation handling.
            throw;
        }
        catch (Exception ex)
        {
            // A UI-facing yield failure must never fail the handler; report it and continue.
            Reporter.ReportWarning($"[{Id}] Error notice could not be yielded: {ex.Message}", ex);
        }
    }








    /// <summary>Reasons the envelope can produce a fallback result.</summary>
    public enum FallbackReason
    {
        /// <summary>The inbound message was <see langword="null" />.</summary>
        NullInput,

        /// <summary>The handler body exceeded the per-call agent budget.</summary>
        Timeout,

        /// <summary>The handler body faulted with an unexpected exception.</summary>
        Fault
    }
}
