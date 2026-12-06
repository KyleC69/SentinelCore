// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ConcurrentGroupTeam.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using Microsoft.Extensions.Logging.Abstractions;

using System.Runtime.CompilerServices;

using SentinelCore.CaseFlowEngine.Infrastructure;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Agents.AgentPresets;
using SentinelCore.Orchestrations.Exceptions;




namespace SentinelCore.Orchestrations.Workflows;





/// <summary>
///     Orchestration that runs a team of analyst agents through a group chat workflow whose speakers are selected in
///     round-robin order by a <see cref="RoundRobinGroupChatManager" />. Derives from
///     <see cref="WorkflowBase" /> so the streaming run boundary (cancellation taxonomy, tracker,
///     disposal ordering) comes from the shared template rather than a duplicated wrapper.
/// </summary>
internal sealed class ConcurrentGroupTeam : WorkflowBase, IOrchestration
{

    private readonly ISentinelAgentFactory _agentFactory;
    private readonly List<AIAgent> _analysts = new(AnalystProfiles.Length);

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
            : base(systemReporter, NullLoggerFactory.Instance)
    {
        _agentFactory = agentFactory ?? throw new ArgumentNullException(nameof(agentFactory));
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
            return WatchRunStreamAsync(run, runTracker, executionCts, token);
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

            _reporter.ReportError(runTracker.BuildSnapshot("was cancelled because its group chat execution budget expired (stall cancellation)"), oce);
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
    ///     The noun this orchestration is named by in stall and budget reporting.
    /// </summary>
    protected override string RunSubject => "group chat";

}
