// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ExecutorProgress.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.Contracts.Abstractions;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Emits executor progress markers into the workflow event stream through the MAF-native
///     <see cref="IWorkflowContext.AddEventAsync" /> mechanism, so where an executor was and what it was
///     doing is visible in the event stream, the run tracker's history, and the reporting pipeline.
/// </summary>
/// <remarks>
///     MAF 1.28.0 has no dedicated custom-event type; a plain <see cref="WorkflowEvent" /> instance is the
///     supported progress-marker shape. Markers carry phase text only — never prompts or payloads.
/// </remarks>
internal static class ExecutorProgress
{



    /// <summary>
    ///     Emits a progress marker describing what the executor is doing or has just done.
    /// </summary>
    /// <param name="context">The workflow context used to publish the event.</param>
    /// <param name="reporter">The system reporter used if emission itself fails.</param>
    /// <param name="message">The phase text, e.g. "[SignalClassifierExecutor] Invoking agent...".</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A task representing the asynchronous emission.</returns>
    public static async ValueTask EmitAsync(IWorkflowContext context, ISystemReporter reporter, string message, CancellationToken cancellationToken)
    {
        try
        {
            await context.AddEventAsync(new WorkflowEvent(message), cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Real cancellation propagates to the handler's cancellation handling.
            throw;
        }
        catch (Exception ex)
        {
            // A telemetry-only failure must never fail the executor; report it and continue.
            reporter.ReportWarning($"Progress marker could not be emitted ({message}): {ex.Message}", ex);
        }
    }
}
