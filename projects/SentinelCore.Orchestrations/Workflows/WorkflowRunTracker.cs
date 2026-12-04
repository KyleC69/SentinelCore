// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         WorkflowRunTracker.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using System.Diagnostics;
using System.Text;

using SentinelCore.Orchestrations.Infrastructure.Diagnostics;




namespace SentinelCore.Orchestrations.Workflows;





/// <summary>
///     Tracks the lifecycle of a single workflow run — start time, received events, yielded outputs, and the
///     pending-work state reported by the latest superstep — so a stalled, halted, cancelled, or output-less
///     run can be reported with a snapshot of where the run was and what was happening when it stopped.
/// </summary>
/// <remarks>
///     Shared run-lifecycle mechanics used by every orchestration's own execution routine; one instance is
///     created per run and is consumed by the single thread that enumerates the run's event stream.
/// </remarks>
internal sealed class WorkflowRunTracker
{
    private int _eventCount;
    private bool? _hasPendingMessages;
    private bool? _hasPendingRequests;

    private readonly object _lock = new();
    private readonly Queue<string> _recentEvents = new(RecentEventHistoryLength);
    private readonly string _runId = Guid.NewGuid().ToString("N")[..8];
    private readonly DateTime _startedAt = DateTime.Now;
    private readonly Stopwatch _uptime = Stopwatch.StartNew();
    private readonly string _workflowName;
    private const int RecentEventHistoryLength = 3;








    /// <summary>
    ///     Initializes a new instance of the <see cref="WorkflowRunTracker" /> class for one workflow run.
    /// </summary>
    /// <param name="workflowName">The display name of the workflow being tracked.</param>
    public WorkflowRunTracker(string workflowName)
    {
        _workflowName = workflowName;

        // Every tracker implies a run, so make sure the span bridge listener exists for this process.
        WorkflowActivityBridge.EnsureStarted();
    }








    /// <summary>
    ///     Gets the number of <see cref="WorkflowOutputEvent" />s observed so far.
    /// </summary>
    public int OutputCount { get; private set; }








    /// <summary>
    ///     Builds a snapshot describing where the run was and what it was happening when it stopped.
    /// </summary>
    /// <param name="terminationReason">A short phrase stating why the run stopped, e.g. an expired execution budget.</param>
    /// <returns>A human-readable snapshot for the reporting pipeline.</returns>
    public string BuildSnapshot(string terminationReason)
    {
        lock (_lock)
        {
            StringBuilder snapshot = new();
            snapshot.Append($"Workflow '{_workflowName}' run {_runId} {terminationReason}: started {_startedAt:HH:mm:ss}, ran for {_uptime.Elapsed:hh\\:mm\\:ss}, {_eventCount} event(s) received, {OutputCount} output event(s) yielded");

            if (_hasPendingRequests == true || _hasPendingMessages == true)
            {
                snapshot.Append($"; the last superstep still reported pending work (requests: {_hasPendingRequests}, messages: {_hasPendingMessages})");
            }

            snapshot.Append(_recentEvents.Count == 0 ? "; no events were received, so the run stopped before producing any event" : $"; last events (oldest first): [{string.Join(" -> ", _recentEvents)}]");

            // Spans that started but never stopped point at the exact operation the run stalled in.
            string inFlightSpans = WorkflowActivityBridge.DescribeInFlight();
            if (inFlightSpans.Length > 0)
            {
                snapshot.Append("; ").Append(inFlightSpans);
            }

            return snapshot.ToString();
        }
    }








    /// <summary>
    ///     Builds a short, stable description of an event for the recent-event history.
    /// </summary>
    /// <param name="evt">The workflow event to describe.</param>
    /// <returns>A concise event description.</returns>
    private static string DescribeEvent(WorkflowEvent evt)
    {
        return evt switch
        {
            ExecutorEvent executorEvent => $"{evt.GetType().Name} ({executorEvent.ExecutorId})",
            SuperStepStartedEvent step => $"{evt.GetType().Name} (step {step.StepNumber})",
            SuperStepCompletedEvent step => $"{evt.GetType().Name} (step {step.StepNumber})",
            RequestInfoEvent requestInfo => $"{evt.GetType().Name} (request {requestInfo.Request.RequestId})",
            WorkflowEvent progressMarker when progressMarker.GetType() == typeof(WorkflowEvent) => $"{evt.GetType().Name} ({progressMarker.Data})",
            _ => evt.GetType().Name
        };
    }








    /// <summary>
    /// Records a workflow event observed during the execution of a workflow run.
    /// </summary>
    /// <param name="evt">
    /// The workflow event that was observed. This could include events such as outputs, 
    /// superstep completions, or other significant occurrences in the workflow's lifecycle.
    /// </param>
    /// <remarks>
    /// This method maintains a short history of recent events for diagnostic purposes, 
    /// such as creating stall snapshots. It also tracks key indicators like pending messages 
    /// or requests from the latest superstep to aid in identifying the state of the workflow 
    /// when issues occur.
    /// </remarks>
    public void RecordEvent(WorkflowEvent evt)
    {
        string description = DescribeEvent(evt);

        lock (_lock)
        {
            _eventCount++;

            if (evt is WorkflowOutputEvent)
            {
                OutputCount++;
            }

            // The latest superstep's pending work is a key stall indicator, so remember it for the snapshot.
            if (evt is SuperStepCompletedEvent superStep && superStep.CompletionInfo is not null)
            {
                _hasPendingMessages = superStep.CompletionInfo.HasPendingMessages;
                _hasPendingRequests = superStep.CompletionInfo.HasPendingRequests;
            }

            _recentEvents.Enqueue(description);
            while (_recentEvents.Count > RecentEventHistoryLength)
            {
                _recentEvents.Dequeue();
            }
        }
    }
}
