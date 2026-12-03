// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ConcurrentGroupTeam.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using System.Runtime.CompilerServices;

using SentinelCore.CaseFlowEngine.Infrastructure;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Agents.AgentPresets;
using SentinelCore.Orchestrations.Exceptions;
using SentinelCore.Orchestrations.Infrastructure.Diagnostics;




namespace SentinelCore.Orchestrations.Workflows;





/// <summary>
///     Orchestration that runs a team of analyst agents through a group chat workflow whose speakers are selected in
///     round-robin order by a <see cref="RoundRobinGroupChatManager" />.
/// </summary>
internal sealed class ConcurrentGroupTeam : IOrchestration
{

    private readonly ISentinelAgentFactory _agentFactory;
    private readonly List<AIAgent> _analysts = new(AnalystProfiles.Length);
    private readonly ISystemReporter _reporter;

    private static readonly (string Name, string Description)[] AnalystProfiles =
    [
            ("AnalystAlpha", "Analyzes assigned evidence and reports findings to the team."),
            ("AnalystBravo", "Cross-checks findings and challenges unsupported conclusions."),
            ("AnalystCharlie", "Correlates findings across sources and summarizes the team's position.")
    ];








    /// <summary>
    ///     Initializes a new instance of the <see cref="ConcurrentGroupTeam" /> class.
    /// </summary>
    /// <param name="agentFactory">The factory used to create the agents that participate in the group chat.</param>
    /// <param name="systemReporter">The reporter used to surface run lifecycle and stall diagnostics.</param>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="agentFactory" /> or
    ///     <paramref name="systemReporter" /> is <see langword="null" />.
    /// </exception>
    internal ConcurrentGroupTeam(ISentinelAgentFactory agentFactory, ISystemReporter systemReporter)
    {
        _agentFactory = agentFactory ?? throw new ArgumentNullException(nameof(agentFactory));
        _reporter = systemReporter ?? throw new ArgumentNullException(nameof(systemReporter));
    }








    /// <summary>
    ///     Gets a human-readable explanation of what this orchestration does and when it is appropriate to use it.
    /// </summary>
    public string Description
    {
        get => "This orchestration is designed to handle concurrent investigations by a team of analysts. It allows for multiple analysts to work on different aspects of an investigation simultaneously, improving efficiency and response time.";
    }








    /// <summary>
    ///     Starts a streaming group chat run for the supplied input message and returns the workflow event stream.
    /// </summary>
    /// <param name="inputMessage">The user message that seeds the group chat.</param>
    /// <param name="token">A <see cref="CancellationToken" /> used to cancel the streaming run.</param>
    /// <returns>The asynchronous stream of <see cref="WorkflowEvent" /> instances produced by the workflow.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when <see cref="InitializeAsync" /> has not created the participating agents, or when the workflow
    ///     rejects the input message or turn token.
    /// </exception>
    /// <exception cref="SentinelCoreExecutionException">Thrown when the group chat run cannot be started.</exception>
    /// <remarks>
    ///     The run is bounded by the shared <see cref="WorkflowBase.ExecutionTimeout" />; when the budget expires
    ///     the run is reported as a stall through the system reporter, cancelled, and its resources are disposed,
    ///     using the same reporting conventions as the other orchestrations.
    /// </remarks>
    public async Task<IAsyncEnumerable<WorkflowEvent>?> ExecuteStreamingAsync(ChatMessage inputMessage, CancellationToken token)
    {
        Throw.IfNull(inputMessage);

        if (_analysts.Count == 0)
        {
            throw new InvalidOperationException($"{nameof(ConcurrentGroupTeam)} must be initialized by calling {nameof(InitializeAsync)} before execution.");
        }

        // Bound the whole run with the shared execution budget so a stalled manager or agent cannot block
        // termination; the linked source also carries the caller's cancellation to the run.
        CancellationTokenSource executionCts = CancellationTokenSource.CreateLinkedTokenSource(token);
        executionCts.CancelAfter(WorkflowBase.ExecutionTimeout);

        // Tracks where the run was and what was happening when it stopped, so stalls and silent ends can be
        // reported through the system reporter pipeline.
        WorkflowRunTracker runTracker = new(Name);

        // The span bridge needs the reporter before its first report; EnsureStarted is idempotent.
        WorkflowActivityBridge.EnsureStarted(_reporter);

        StreamingRun? run = null;

        try
        {
            Workflow workflow = AgentWorkflowBuilder.CreateGroupChatBuilderWith(agents => new RoundRobinGroupChatManager(agents)).AddParticipants(_analysts).Build();

            run = await InProcessExecution.OpenStreamingAsync(workflow, cancellationToken: executionCts.Token).ConfigureAwait(false);

            if (!await run.TrySendMessageAsync(new List<ChatMessage> { inputMessage }).ConfigureAwait(false))
            {
                await run.DisposeAsync().ConfigureAwait(false);
                run = null;
                throw new InvalidOperationException("The group chat workflow rejected the input message.");
            }

            if (!await run.TrySendMessageAsync(new TurnToken(emitEvents: true)).ConfigureAwait(false))
            {
                await run.DisposeAsync().ConfigureAwait(false);
                run = null;
                throw new InvalidOperationException("The group chat workflow rejected the turn token.");
            }

            // The returned stream owns the run (and the linked CTS) and disposes both when enumeration ends.
            return StreamWorkflowEventsAsync(run, runTracker, executionCts, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // The caller (or app shutdown) cancelled the run, so it propagates unchanged.
            executionCts.Dispose();

            if (run is not null)
            {
                await run.DisposeAsync().ConfigureAwait(false);
            }

            throw;
        }
        catch (OperationCanceledException oce)
        {
            // Only the shared execution budget can cancel the linked source without the caller's token, so report
            // a stall snapshot before surfacing the cancellation as a descriptive failure.
            executionCts.Dispose();

            if (run is not null)
            {
                await run.DisposeAsync().ConfigureAwait(false);
            }

            _reporter.ReportError(runTracker.BuildSnapshot("was cancelled because its execution budget expired (stall cancellation)"), oce);
            throw new SentinelCoreExecutionException($"The group chat did not finish within its {WorkflowBase.ExecutionTimeout.TotalMinutes:0}-minute execution budget and was cancelled.", oce);
        }
        catch (Exception ex)
        {
            executionCts.Dispose();

            if (run is not null)
            {
                await run.DisposeAsync().ConfigureAwait(false);
            }

            throw new SentinelCoreExecutionException("Failed to start the concurrent group team workflow.", ex);
        }
    }








    /// <summary>
    ///     Creates the analyst agents that participate in the group chat. Repeated calls after the participants exist are
    ///     no-ops, so callers may invoke it before every execution.
    /// </summary>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous initialization operation.</returns>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_analysts.Count > 0)
        {
            return;
        }

        foreach ((string name, string description) in AnalystProfiles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _analysts.Add(await _agentFactory.CreateAgentAsync(AgentPreset.WorkerAgent, name, description).ConfigureAwait(false));
        }
    }








    /// <summary>
    ///     Gets the display name used to identify this orchestration to callers and in diagnostics.
    /// </summary>
    public string Name
    {
        get => "Concurrent Group Investigation Team";
    }








    /// <summary>
    ///     Projects the streaming run into the workflow event stream and disposes the run when enumeration
    ///     completes. Every observed event is recorded in the run tracker so a stalled, halted, cancelled, or
    ///     output-less run can be reported with a snapshot of where it stopped, following the same reporting
    ///     conventions as the other orchestrations. Events are reported exactly once by the consumer through
    ///     the unified <see cref="IWorkflowEventProcessor" /> pipeline, never inside the stream wrapper itself.
    /// </summary>
    /// <param name="run">The started streaming run.</param>
    /// <param name="runTracker">The tracker recording the run's lifecycle.</param>
    /// <param name="executionCts">The linked cancellation source backing the run's token.</param>
    /// <param name="callerToken">The caller's cancellation token, used to distinguish user cancellation from budget expiry.</param>
    /// <returns>The asynchronous stream of <see cref="WorkflowEvent" /> instances produced by the run.</returns>
    private async IAsyncEnumerable<WorkflowEvent> StreamWorkflowEventsAsync(StreamingRun run, WorkflowRunTracker runTracker, CancellationTokenSource executionCts, [EnumeratorCancellation] CancellationToken callerToken)
    {
        IAsyncEnumerator<WorkflowEvent> stream = run.WatchStreamAsync(blockOnPendingRequest: false, cancellationToken: executionCts.Token).GetAsyncEnumerator(callerToken);

        try
        {
            try
            {
                while (true)
                {
                    WorkflowEvent currentEvent;

                    try
                    {
                        if (!await stream.MoveNextAsync().ConfigureAwait(false))
                        {
                            break;
                        }

                        currentEvent = stream.Current;
                    }
                    catch (OperationCanceledException) when (callerToken.IsCancellationRequested)
                    {
                        // The caller (or app shutdown) cancelled the run, so it propagates unchanged.
                        throw;
                    }
                    catch (OperationCanceledException oce) when (executionCts.IsCancellationRequested)
                    {
                        // Only the shared execution budget can cancel the linked source without the caller's token,
                        // so report a stall snapshot before surfacing the cancellation as a descriptive failure.
                        _reporter.ReportError(runTracker.BuildSnapshot("was cancelled because its execution budget expired (stall cancellation)"), oce);
                        throw new SentinelCoreExecutionException($"The group chat did not finish within its {WorkflowBase.ExecutionTimeout.TotalMinutes:0}-minute execution budget and was cancelled.", oce);
                    }

                    runTracker.RecordEvent(currentEvent);
                    yield return currentEvent;
                }

                if (runTracker.OutputCount == 0)
                {
                    _reporter.ReportWarning(runTracker.BuildSnapshot("ended without yielding any output"));
                }
            }
            finally
            {
                // The stream enumerator is disposed before the run, mirroring the prior await-foreach ordering.
                await stream.DisposeAsync().ConfigureAwait(false);
                await run.DisposeAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            // Dispose the linked CTS only after the stream and the run are disposed, so nothing still
            // referencing the run's token can observe a disposed source.
            executionCts.Dispose();
        }
    }
}