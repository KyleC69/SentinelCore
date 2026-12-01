// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         WorkflowActivityBridge.cs
// Author: Kyle L. Crowder
// Build Num:  112518



using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;

using SentinelCore.Contracts.Abstractions;





namespace SentinelCore.Orchestrations.Infrastructure.Diagnostics;





/// <summary>
///     Bridges SentinelCore OpenTelemetry spans — the root <see cref="SentinelCoreDiagnostics.ActivitySourceName" />
///     source and its namespace-mapped sources such as
///     <see cref="SentinelCoreDiagnostics.ExecutorsActivitySourceName" /> — into the system reporter
///     pipeline, and keeps a registry of spans that started but never stopped so a stalled run can be
///     reported with the exact operations that were in flight when it stopped.
/// </summary>
/// <remarks>
///     A stalled workflow usually leaves at least one span open — the agent call or executor step that
///     never returned. Normal lifecycle is reported at Debug severity so the status channel stays quiet
///     during healthy runs; spans that end in an error state are reported at error severity, and the
///     in-flight list is surfaced through <see cref="DescribeInFlight" /> by stall snapshots.
/// </remarks>
internal static class WorkflowActivityBridge
{
    private const int MaxInFlightSpansReported = 15;

    private static readonly ConcurrentDictionary<string, InFlightSpan> InFlightSpans = new(StringComparer.Ordinal);
    private static int _started;
    private static volatile ISystemReporter? _reporter;

    private sealed record InFlightSpan(string OperationName, DateTime StartedAt, Stopwatch Uptime);







    /// <summary>
    ///     Starts bridging SentinelCore spans into the reporting pipeline. Idempotent; the listener is
    ///     registered exactly once per process, and later calls may refresh the reporter used for reports.
    /// </summary>
    /// <param name="reporter">An optional reporter to route span reports through.</param>
    public static void EnsureStarted(ISystemReporter? reporter = null)
    {
        if (reporter is not null)
        {
            _reporter = reporter;
        }

        if (Interlocked.Exchange(ref _started, 1) == 1)
        {
            return;
        }

        // This listener must exist even when OpenTelemetry export is disabled: without any listener the
        // ActivitySource creates no activities at all, and the in-flight registry would stay empty.
        // Namespace-mapped sources (SentinelCore.<area>) are bridged alongside the root source so executor
        // spans reach the reporting pipeline and the stall snapshots.
        ActivityListener listener = new()
        {
            ShouldListenTo = static source =>
                string.Equals(source.Name, SentinelCoreDiagnostics.ActivitySourceName, StringComparison.Ordinal)
                || source.Name.StartsWith($"{SentinelCoreDiagnostics.ActivitySourceName}.", StringComparison.Ordinal),
            Sample = static (ref ActivityCreationOptions<ActivityContext> options) => ActivitySamplingResult.AllData,
            ActivityStarted = OnActivityStarted,
            ActivityStopped = OnActivityStopped
        };
        ActivitySource.AddActivityListener(listener);
    }







    /// <summary>
    ///     Describes the spans that are currently open, oldest first, for inclusion in stall snapshots.
    /// </summary>
    /// <returns>
    ///     A phrase such as "in-flight spans: chat.generate (started 17:40:12, elapsed 03:12)", or an empty
    ///     string when no span is open.
    /// </returns>
    public static string DescribeInFlight()
    {
        if (InFlightSpans.IsEmpty)
        {
            return string.Empty;
        }

        List<InFlightSpan> spans = [.. InFlightSpans.Values.OrderBy(static span => span.StartedAt)];
        StringBuilder description = new("in-flight spans: ");

        description.Append(string.Join(", ", spans.Take(MaxInFlightSpansReported).Select(static span => $"{span.OperationName} (started {span.StartedAt:HH:mm:ss}, elapsed {span.Uptime.Elapsed:mm\\:ss})")));

        if (spans.Count > MaxInFlightSpansReported)
        {
            description.Append($" (+{spans.Count - MaxInFlightSpansReported} more)");
        }

        return description.ToString();
    }







    private static void OnActivityStarted(Activity activity)
    {
        // Activity.Id is nullable in the OpenTelemetry API; a span without an id cannot be
        // tracked or released, so it is excluded from the in-flight registry entirely.
        if (activity.Id is null)
        {
            return;
        }

        InFlightSpans[activity.Id] = new(activity.OperationName, DateTime.Now, Stopwatch.StartNew());
        _reporter?.ReportDebug($"Span started: {activity.OperationName}");
    }

    private static void OnActivityStopped(Activity activity)
    {
        // Mirrors OnActivityStarted: untracked (null-id) spans have nothing to release.
        if (activity.Id is null || !InFlightSpans.TryRemove(activity.Id, out InFlightSpan? span))
        {
            return;
        }

        TimeSpan duration = activity.Duration > TimeSpan.Zero ? activity.Duration : span.Uptime.Elapsed;

        if (activity.Status == ActivityStatusCode.Error)
        {
            _reporter?.ReportError($"Span '{activity.OperationName}' failed after {duration:hh\\:mm\\:ss}{(activity.StatusDescription is null ? string.Empty : $": {activity.StatusDescription}")}");
        }
        else
        {
            _reporter?.ReportDebug($"Span completed: {activity.OperationName} in {duration:hh\\:mm\\:ss}");
        }
    }
}
