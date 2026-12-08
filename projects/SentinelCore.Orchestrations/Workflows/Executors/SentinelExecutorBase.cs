// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         SentinelExecutorBase.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using System.Text;

using SentinelCore.Contracts.Abstractions;

using ChatMessage = Microsoft.Extensions.AI.ChatMessage;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Abstract sentinel base class for every SentinelCore workflow <see cref="Executor" />
///     (MAF: Microsoft Agent Framework). Encodes the executor invariants that would otherwise be
///     duplicated executor-by-executor: identity, reporting channel, tracing, and the single
///     canonical execution envelope.
/// </summary>
/// <remarks>
///     <para>
///         <b>MAF compatibility.</b> The base derives from the non-generic <see cref="Executor" />
///         and defines <b>no</b> <c>ConfigureProtocol</c> implementation. The MAF source generator
///         emits <c>ConfigureProtocol</c> per leaf class and chains through the inheritance chain
///         only when an intermediate type declares one; with none declared, leaf generation is
///         unchanged, so the <c>[MessageHandler]</c> / <c>[YieldsOutput]</c> /
///         <c>[SendsMessage]</c> route attributes keep doing their compile-time validation work.
///     </para>
///     <para>
///         <b>Leaves stay partial, sealed and handler-owning.</b> Derived executors keep the
///         <c>partial</c> keyword (required by the generator), declare their own
///         <c>[MessageHandler]</c> methods, and express variable behavior only — identity,
///         reporting, tracing, and egress semantics are supplied here.
///     </para>
///     <para>
///         <b>Egress is the envelope's job.</b> Handlers return a <see cref="StepOutcome{T}" />.
///         The envelope, and only the envelope, crosses the graph: a
///         <see cref="StepOutcome{T}.Continue" /> outcome sends its payload along the executor's
///         edges; a <see cref="StepOutcome{T}.Halt" /> outcome sends nothing. Faults, timeouts and
///         null input always resolve to a halt, so operator-facing text can never be routed as work.
///         Reporting, tracing, null validation and cooperative cancellation propagation all live
///         here so handlers never implement them.
///     </para>
/// </remarks>
[Obsolete("Base class will be removed. It over complicates the entire execution pipline for little to no value.")]
public abstract class SentinelExecutorBase : Executor
{



    /// <summary>
    ///     Initializes a new instance of the <see cref="SentinelExecutorBase" /> class using the
    ///     canonical explicit-egress policy.
    /// </summary>
    /// <param name="id">The unique executor identifier; also the tracing and reporting name.</param>
    /// <param name="reporter">The system reporter for logging and event publishing.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="reporter" /> is <see langword="null" />.</exception>
    protected SentinelExecutorBase(string id, ISystemReporter reporter) : base(id)
    {
        if (reporter == null)
        {
            throw new ArgumentNullException(nameof(reporter), "Reporter cannot be null.");
        }

        Reporter = reporter;

    }









    /// <summary>
    ///     Initializes a new instance of the <see cref="SentinelExecutorBase" /> class with an
    ///     explicit MAF <see cref="ExecutorOptions" /> policy.
    /// </summary>
    /// <param name="id">The unique executor identifier; also the tracing and reporting name.</param>
    /// <param name="reporter">The system reporter for logging and event publishing.</param>
    /// <param name="options">The executor output policy.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="reporter" /> is <see langword="null" />.</exception>
    protected SentinelExecutorBase(string id, ISystemReporter reporter, ExecutorOptions options) : base(id, options)
    {
        Reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
    }








    /// <summary>
    ///     Gets the system reporting channel. Never <see langword="null" /> after construction.
    /// </summary>
    protected ISystemReporter Reporter { get; }








    /// <summary>
    ///     Reports terminal completion once per handler body invocation.
    /// </summary>
    /// <param name="sent">The payload that crossed the graph, or <see langword="null" /> when the step halted.</param>
    private void ReportCompleted(object? sent)
    {
        Reporter.ReportInfo(sent is null ? $"[{Id}] Completed successfully. Step halted; nothing was sent." : $"[{Id}] Completed successfully. Sent: {sent.GetType().Name}.");
    }








    /// <summary>
    ///     Builds the structured fault record: what failed, where, with which exception. The file
    ///     log renders only the report message, so the stack trace is embedded here to reach it; the
    ///     exception object still rides alongside for publishers that render exceptions.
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
    ///     The handler execution envelope. Wraps one handler invocation with the canonical executor
    ///     scaffolding, performs the outcome's egress, and returns the payload that crossed the graph.
    /// </summary>
    /// <typeparam name="TInput">The handler's input message type.</typeparam>
    /// <typeparam name="TResult">The handler's outbound payload type.</typeparam>
    /// <param name="input">The inbound message or <see langword="null" />.</param>
    /// <param name="context">The workflow context for sending, yielding and shared-state access.</param>
    /// <param name="handlerBody">The executor's behaviour. Returns the outcome; performs no egress itself.</param>
    /// <param name="haltNotice">The operator-visible notice yielded when input is null, the body times out, or the body faults.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>
    ///     The payload sent on a continue outcome, or <see langword="default" /> on a halt. The return value
    ///     is retained so handler signatures stay stable; MAF neither sends nor yields it (auto-send and
    ///     auto-yield are both disabled for every Sentinel executor).
    /// </returns>
    /// <remarks>
    ///     <see cref="TimeoutException" /> and <see cref="OperationCanceledException" /> are treated
    ///     distinctly: cancellation propagates, while a timeout is reported and halts the step so the
    ///     run stays alive and visible. A step that halts never sends, which keeps fallback text out of
    ///     the graph.
    /// </remarks>
    protected async ValueTask<TResult?> RunAsync<TInput, TResult>(TInput? input, IWorkflowContext context, Func<IWorkflowContext, CancellationToken, ValueTask<StepOutcome<TResult>>> handlerBody, string haltNotice, CancellationToken cancellationToken)
    {

        Reporter.ReportInfo($"[{Id}] Starting execution. Input type: {input?.GetType().Name ?? "null"}.");

        // --- Null validation: fail-safe before any domain logic runs ---
        if (input is null)
        {
            Reporter.ReportError($"[{Id}] Input message was null. Halting without domain processing.");
            await HaltAsync(context, haltNotice, cancellationToken).ConfigureAwait(false);
            ReportCompleted(null);
            return default;
        }

        try
        {
            StepOutcome<TResult> outcome = await handlerBody(context, cancellationToken).ConfigureAwait(false);

            if (!outcome.IsContinue)
            {
                // A halt yields its own notice, if any, and sends nothing.
                await HaltAsync(context, outcome.Notice, cancellationToken).ConfigureAwait(false);
                ReportCompleted(null);
                return default;
            }

            TResult payload = outcome.Payload!;

            // The envelope owns the crossing: exactly one send per continue outcome.
            await context.SendMessageAsync(payload, cancellationToken).ConfigureAwait(false);

            if (outcome.Notice is not null)
            {
                await HaltAsync(context, outcome.Notice, cancellationToken).ConfigureAwait(false);
            }

            ReportCompleted(payload);
            return payload;
        }
        catch (TimeoutException timeoutEx)
        {
            // The per-call agent budget expired — a hung agent call, not a cancellation.
            Reporter.ReportError($"[{Id}] The handler did not complete within its {WorkflowBase.AgentCallTimeout.TotalMinutes:0}-minute per-call budget (hung call).", timeoutEx);
            await HaltAsync(context, haltNotice, cancellationToken).ConfigureAwait(false);
            ReportCompleted(null);
            return default;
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
            await HaltAsync(context, haltNotice, cancellationToken).ConfigureAwait(false);
            ReportCompleted(null);
            return default;
        }
    }








    /// <summary>
    ///     Void-result variant of the handler execution envelope for handlers that never continue the graph
    ///     with a payload type of their own.
    /// </summary>
    /// <typeparam name="TInput">The handler's input message type.</typeparam>
    /// <param name="input">The inbound message or <see langword="null" />.</param>
    /// <param name="context">The workflow context for sending, yielding and shared-state access.</param>
    /// <param name="handlerBody">The executor's behaviour. Returns the outcome; performs no egress itself.</param>
    /// <param name="haltNotice">The operator-visible notice yielded when input is null, the body times out, or the body faults.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    protected async ValueTask RunAsync<TInput>(TInput? input, IWorkflowContext context, Func<IWorkflowContext, CancellationToken, ValueTask<StepOutcome<object?>>> handlerBody, string haltNotice, CancellationToken cancellationToken)
    {
        await RunAsync<TInput, object?>(input, context, handlerBody, haltNotice, cancellationToken).ConfigureAwait(false);
    }








    /// <summary>
    ///     Applies the halt path: yields the notice when present and never sends.
    /// </summary>
    /// <param name="context">The workflow context.</param>
    /// <param name="notice">The notice text, or <see langword="null" /> to yield nothing.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <remarks>
    ///     A yield failure is reported at warning severity and never fails the step; real cancellation
    ///     still propagates.
    /// </remarks>
    private async ValueTask HaltAsync(IWorkflowContext context, string? notice, CancellationToken cancellationToken)
    {
        if (notice is null)
        {
            return;
        }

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




}
