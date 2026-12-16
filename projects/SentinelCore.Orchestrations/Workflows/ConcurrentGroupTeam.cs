// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ConcurrentGroupTeam.cs
// Author: Kyle L. Crowder
// Build Num:  121010



using SentinelCore.CaseFlowEngine.Infrastructure;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Agents.AgentPresets;
using SentinelCore.Orchestrations.Exceptions;
using SentinelCore.Orchestrations.Services;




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
    internal ConcurrentGroupTeam(ISentinelAgentFactory agentFactory, ISystemReporter systemReporter, IWorkflowEventProcessor eventProcessor, OrchestrationOptions orchestrationOptions) : base(systemReporter, eventProcessor, orchestrationOptions)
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
    ///     Executes a streaming group chat workflow for the provided input message and returns an asynchronous stream of
    ///     workflow events.
    /// </summary>
    /// <param name="inputMessage">The input message that initializes the group chat workflow.</param>
    /// <param name="token">A <see cref="CancellationToken" /> to observe while waiting for the task to complete.</param>
    /// <returns>
    ///     An asynchronous stream of <see cref="WorkflowEvent" /> instances representing the events generated during the
    ///     workflow execution.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown if the workflow is not properly initialized, or if the input message or token is invalid.
    /// </exception>
    /// <exception cref="SentinelCoreExecutionException">
    ///     Thrown if the workflow fails to start or encounters an error during execution.
    /// </exception>
    /// <remarks>
    ///     The execution is constrained by the shared <see cref="WorkflowBase.ExecutionTimeout" />. If the timeout is reached,
    ///     the workflow is canceled,
    ///     resources are disposed, and the stall is reported using the system's reporting conventions.
    /// </remarks>
    public async Task<IAsyncEnumerable<WorkflowEvent>?> ExecuteStreamingAsync(ChatMessage inputMessage, CancellationToken token)
    {
        Throw.IfNull(inputMessage);

        if (_analysts.Count == 0)
        {
            throw new InvalidOperationException($"{nameof(ConcurrentGroupTeam)} must be initialized by calling {nameof(InitializeAsync)} before execution.");
        }



        StreamingRun? run = null;

        try
        {
            Workflow workflow = AgentWorkflowBuilder.CreateGroupChatBuilderWith(agents => new RoundRobinGroupChatManager(agents)).AddParticipants(_analysts).Build();


            // Create a checkpoint manager to manage checkpoints
            CheckpointManager checkpointManager = CheckpointManager.CreateInMemory();

            run = await InProcessExecution.RunStreamingAsync(workflow, inputMessage, checkpointManager, cancellationToken: token).AsTask().WaitAsync(token).ConfigureAwait(false);

            await foreach (WorkflowEvent evt in run.WatchStreamAsync(token))
            {
                Console.WriteLine(_eventProcessor.ProcessEvent(evt));

            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {

            if (run is not null)
            {
                await run.DisposeAsync().ConfigureAwait(false);
            }

            throw;
        }
        catch (OperationCanceledException oce)
        {

            if (run is not null)
            {
                await run.DisposeAsync().ConfigureAwait(false);
            }

            throw new SentinelCoreExecutionException($"The group chat did not finish within its {ExecutionTimeout.TotalMinutes:0}-minute execution budget and was cancelled.", oce);
        }
        catch (Exception ex)
        {

            if (run is not null)
            {
                await run.DisposeAsync().ConfigureAwait(false);
            }

            throw new SentinelCoreExecutionException("Failed to start the concurrent group team workflow.", ex);
        }

        return null;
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








    public string Name { get; }
}
