// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ExecutorActivity.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using System.Diagnostics;

using SentinelCore.Orchestrations.Infrastructure.Diagnostics;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Emits executor spans in the <see cref="SentinelCoreDiagnostics.ExecutorsActivitySourceName" />
///     activity source so every executor — agent-backed or deterministic — is traceable by executor
///     name and operation, independent of the workflow that contains it.
/// </summary>
/// <remarks>
///     Span names follow <c>&lt;ExecutorName&gt;.&lt;operation&gt;</c>: <c>.begin</c> marks invocation,
///     <c>.handle</c> spans the handler body (the span that stays in flight while the executor works),
///     and <c>.end</c> marks completion. The <see cref="Scope" /> returned by <see cref="Handle" />
///     emits the <c>.end</c> span on disposal, so completion is recorded on every exit path — success,
///     fallback, cancellation, or exception — without extra calls in the handlers.
/// </remarks>
internal static class ExecutorActivity
{
    /// <summary>
    ///     Emits the invocation marker span <c>&lt;ExecutorName&gt;.begin</c>.
    /// </summary>
    /// <param name="executorName">The executor's display name, e.g. <c>Name</c> or <c>Id</c>.</param>
    public static void Begin(string executorName)
    {
        Start(executorName, "begin")?.Dispose();
    }








    /// <summary>
    ///     Starts a handler span named <c>&lt;ExecutorName&gt;.handle</c> for a single handler invocation.
    /// </summary>
    /// <param name="executorName">
    ///     The display name of the executor, such as <c>Name</c> or <c>Id</c>.
    /// </param>
    /// <returns>
    ///     A <see cref="Scope" /> instance that emits the <c>&lt;ExecutorName&gt;.end</c> span and closes the span upon
    ///     disposal.
    /// </returns>
    /// <remarks>
    ///     This method ensures that the lifecycle of the handler span is properly traced. The returned <see cref="Scope" />
    ///     guarantees that the <c>.end</c> span is emitted on every exit path, including success, fallback, cancellation,
    ///     or exception, without requiring additional calls in the handler.
    /// </remarks>
    public static Scope Handle(string executorName)
    {
        return new Scope(Start(executorName, "handle"), $"{executorName}.end");
    }








    /// <summary>
    ///     Starts a new activity for the specified executor and operation.
    /// </summary>
    /// <param name="executorName">
    ///     The name of the executor for which the activity is being started. This is used to identify
    ///     the executor in the activity trace.
    /// </param>
    /// <param name="operation">
    ///     The operation being performed by the executor. This is appended to the executor name to
    ///     form the span name in the format <c>&lt;ExecutorName&gt;.&lt;operation&gt;</c>.
    /// </param>
    /// <returns>
    ///     An <see cref="Activity" /> instance representing the started activity, or <c>null</c> if
    ///     activity tracing is not enabled.
    /// </returns>
    /// <remarks>
    ///     The activity is started using the <see cref="SentinelCoreDiagnostics.ExecutorsActivitySource" />.
    ///     The caller is responsible for disposing of the returned <see cref="Activity" /> to ensure
    ///     proper completion of the activity.
    /// </remarks>
    private static Activity? Start(string executorName, string operation)
    {
        return SentinelCoreDiagnostics.ExecutorsActivitySource.StartActivity($"{executorName}.{operation}");
    }








    /// <summary>
    ///     Represents a scope that manages the lifecycle of an activity span for a handler invocation.
    /// </summary>
    /// <remarks>
    ///     This struct is responsible for owning the <c>&lt;ExecutorName&gt;.handle</c> span during the execution of a
    ///     handler.
    ///     It ensures that the span is properly disposed of when the handler completes, emitting a completion marker span
    ///     <c>&lt;ExecutorName&gt;.end</c> and closing the handle span.
    /// </remarks>
    public readonly struct Scope : IDisposable
    {
        private readonly Activity? _activity;
        private readonly string _endSpanName;








        internal Scope(Activity? activity, string endSpanName)
        {
            _activity = activity;
            _endSpanName = endSpanName;
        }








        /// <summary>
        ///     Emits the completion marker span <c>&lt;ExecutorName&gt;.end</c> and closes the handle span.
        /// </summary>
        public readonly void Dispose()
        {
            // Emit .end while the handle span is still current so the marker is parented to it.
            SentinelCoreDiagnostics.ExecutorsActivitySource.StartActivity(_endSpanName)?.Dispose();
            _activity?.Dispose();
        }
    }
}