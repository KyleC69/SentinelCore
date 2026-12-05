// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         TheCoreWorkflow.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

using Microsoft.Extensions.Logging;

using SentinelCore.CaseFlowEngine.Infrastructure;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Agents;
using SentinelCore.Orchestrations.Agents.AgentPresets;
using SentinelCore.Orchestrations.Application;
using SentinelCore.Orchestrations.Exceptions;
using SentinelCore.Orchestrations.Infrastructure.DependencyInjection;
using SentinelCore.Orchestrations.Models;
using SentinelCore.Orchestrations.Workflows.Executors;

using SentinelChatMessageExtensions = SentinelCore.Orchestrations.Models.ChatMessageExtensions;




namespace SentinelCore.Orchestrations.Workflows;





/// <summary>
///     Orchestrates the core multi-agent workflow that classifies incoming signals and routes them to appropriate
///     executors, coordinating agents, safety checks, evidence gathering, and escalation.
/// </summary>
/// <remarks>
///     Sealed orchestration that composes agent and non-agent executors, builds a MAG-based
///     evidence-gathering sub-workflow, and visualizes the workflow graph. Use BuildWorkflow asynchronously to construct
///     the Workflow and ExecuteAsync to run it with a ChatMessage; execution produces WorkflowEvent entries and may return
///     a WorkflowExecutionResult. Constructor enforces required dependencies via constructor injection and throws on null
///     arguments.
/// </remarks>
public sealed class TheCoreWorkflow : WorkflowBase, IOrchestration
{
    private AIAgent? _adversarialAgent;


    private readonly ISentinelAgentFactory _agentFactory;

    private bool _agentInitialized;


    private AIAgent? _evidenceCollectorAgent;
    private readonly ExecutorFactory _executorFactory;
    private AIAgent? _finalReportWriterAgent;

    private readonly object _initLock = new();
    private SemaphoreSlim _initializationGate = new(1, 1);
    private volatile bool _isInitialized;

    private AIAgent? _managerAgent;
    private AIAgent? _researcherAgent;



    // Pre-created sub-workflow agents (initialized once via InitializeAsync)
    private AIAgent? _safetyAgent;
    // Pre-created agents and sessions (initialized once via InitializeAsync)


    // TheCore and sub-workflow agents (initialized once via InitializeAsync)
    private AIAgent? _theCoreAgent;
    private AgentSession? _theCoreSession;
    private Workflow? _theCoreWorkflow;








    /// <summary>
    ///     Initializes a new instance of the <see cref="TheCoreWorkflow" /> class.
    /// </summary>
    /// <param name="systemReporter">
    ///     An instance of <see cref="ISystemReporter" /> used for reporting system-level events or errors.
    /// </param>
    /// <param name="agentFactory">
    ///     An instance of <see cref="ISentinelAgentFactory" /> used to create agents for the workflow.
    /// </param>
    /// <param name="serviceProvider">
    ///     An instance of <see cref="IServiceProvider" /> used to resolve service dependencies.
    /// </param>
    /// <param name="loggerFactory">
    ///     An instance of <see cref="ILoggerFactory" /> used to create logger instances.
    /// </param>
    /// <exception cref="ArgumentNullException">
    ///     Thrown if any of the provided parameters are <c>null</c>.
    /// </exception>
    public TheCoreWorkflow(ISystemReporter systemReporter, ISentinelAgentFactory agentFactory, IServiceProvider serviceProvider, ILoggerFactory loggerFactory) : base(systemReporter, loggerFactory)
    {
        Throw.IfNull(systemReporter);
        Throw.IfNull(agentFactory);
        Throw.IfNull(serviceProvider);
        Throw.IfNull(loggerFactory);

        _agentFactory = agentFactory;
        _executorFactory = new(serviceProvider);
    }








    /// <summary>
    ///     Gets a description of the core multi-agent and non-agent workflow.
    /// </summary>
    /// <value>
    ///     A string that provides a detailed explanation of the workflow's purpose, structure, and functionality.
    ///     The description outlines how the workflow classifies incoming signals, routes them to appropriate executors,
    ///     and ensures a structured approach to handling scenarios such as investigation, direct answers, safety concerns,
    ///     and escalation to human operators.
    /// </value>
    public string Description { get; } = """
                                         TheCore is a multi-agent and non-agent workflow that starts with a set of safeties, classifies an incoming signal and routes it
                                         to the appropriate executor based on the classification result. It demonstrates a structured approach
                                         to handling various scenarios, including investigation, direct answers, safety concerns, and escalation
                                         to human operators. The workflow is designed to ensure that each step is executed by the appropriate
                                         agent or executor, providing a clear and efficient process for managing complex tasks.
                                         """;








    /// <summary>
    ///     Executes the core workflow asynchronously.
    /// </summary>
    /// <param name="input"></param>
    /// <param name="cancellationToken">A <see cref="CancellationToken" /> to observe while waiting for the task to complete.</param>
    /// <returns>
    ///     A task representing the asynchronous operation, which upon completion provides a
    ///     <see cref="WorkflowExecutionOutput" />.
    /// </returns>
    /// <remarks>
    ///     The run is bounded by the shared <see cref="WorkflowBase.ExecutionTimeout" />; when the budget expires the
    ///     run is reported as a stall through the system reporter, cancelled, and its resources are disposed.
    /// </remarks>
    public async Task<IAsyncEnumerable<WorkflowEvent>?> ExecuteStreamingAsync(ChatMessage input, CancellationToken token)
    {
        Throw.IfNull(input);

        CancellationTokenSource executionCts = CancellationTokenSource.CreateLinkedTokenSource(token);

        // Bound the whole run with the shared execution budget so a stalled provider or executor cannot block
        // termination; the linked source also carries the caller's cancellation to the run.
        executionCts.CancelAfter(ExecutionTimeout);

        // Tracks where the run was and what was happening when it stopped, so stalls and silent ends can be
        // reported through the system reporter pipeline.
        WorkflowRunTracker runTracker = new(Name);

        try
        {
            // Initialization is a precondition of this method, not a nullable-flow fact the
            // compiler can see; fail fast with a named error rather than passing null into MAF.
            Workflow theCoreWorkflow = _theCoreWorkflow ?? throw new InvalidOperationException($"{nameof(TheCoreWorkflow)} is not initialized. Call {nameof(InitializeAsync)} before {nameof(ExecuteStreamingAsync)}.");

            // Create a checkpoint manager to manage checkpoints
            CheckpointManager checkpointManager = CheckpointManager.CreateInMemory();


            StreamingRun run = await InProcessExecution.RunStreamingAsync(theCoreWorkflow, input,checkpointManager, cancellationToken: executionCts.Token).AsTask().WaitAsync(RunStartupTimeout, executionCts.Token).ConfigureAwait(false);

            // The workflow's executors receive the input directly from RunStreamingAsync, and no executor in
            // this graph accepts a TurnToken: agent turns happen inside handler bodies, and the one nested
            // run that needs a turn token (the evidence-gathering team) has it issued by SubWorkflowExecutor
            // after the objective is queued. Sending a TurnToken here always reports false, so none is sent.

            // Return a stream that disposes the run (and the linked CTS) when enumeration ends, because
            // MAF keeps exclusive ownership of the cached workflow instance until the run is disposed.
            return WatchWorkflowStreamAsync(run, runTracker, executionCts, token);
        }
        catch (Exception ex)
        {
            executionCts.Dispose();
            throw new SentinelCoreExecutionException("Failed to execute the workflow.", ex);
        }
    }








    /// <summary>
    ///     Initializes agents and other resources required for workflow execution.
    ///     Should be called once before any calls to <see cref="ExecuteAsync" />.
    ///     Idempotent: repeated calls after a successful initialization return immediately
    ///     without rebuilding agents, so callers (e.g. <see cref="OrchestrationControl" />)
    ///     may safely invoke this before every execution.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    [Experimental("MAAI001")]
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_isInitialized)
        {
            // Already initialized — nothing to do. This makes the method idempotent
            // so per-send callers do not have to track initialization state themselves.
            return;
        }

        lock (_initLock)
        {
            if (_isInitialized)
            {
                // Double-checked locking: another thread completed initialization
                // while we waited for the lock.
                return;
            }

        }

        await EnsureAgentInitializedAsync(cancellationToken);

    }








    /// <summary>
    ///     Gets the name of the workflow.
    /// </summary>
    /// <value>
    ///     A string representing the name of the workflow. For this implementation, it is set to the name of the class,
    ///     <see cref="TheCoreWorkflow" />.
    /// </value>
    /// <remarks>
    ///     The <c>Name</c> property provides a consistent identifier for the workflow, which can be used for logging,
    ///     debugging, or orchestration purposes.
    /// </remarks>
    public string Name { get; } = nameof(TheCoreWorkflow);








    /// <summary>
    ///     Constructs and configures the evidence gathering sub-workflow for the Multi-Agent Group (MAG).
    /// </summary>
    /// <remarks>
    ///     This method initializes and composes a sub-workflow using the <see cref="MagenticWorkflowBuilder" />.
    ///     It ensures that all required agents are available before building the workflow.
    ///     The resulting workflow is tailored for evidence collection to support TheCore's hypothesis.
    /// </remarks>
    /// <returns>
    ///     A fully configured <see cref="Workflow" /> instance representing the evidence gathering sub-workflow.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    ///     Thrown if any of the required agents (_magManagerAgent, _windowsWorkerAgent1, _windowsWorkerAgent2,
    ///     _windowsWorkerAgent3, or
    ///     _windowsWorkerAgent4) are null.
    /// </exception>
    [Experimental("MAAI001")]
    private Workflow BuildEvidenceGatheringSubWorkflow()
    {
        // Fail fast with named errors instead of passing nullable participants into the builder.
        Throw.IfNull(_managerAgent);
        Throw.IfNull(_evidenceCollectorAgent);
        Throw.IfNull(_adversarialAgent);
        Throw.IfNull(_researcherAgent);
        Throw.IfNull(_finalReportWriterAgent);

        MagenticPromptOverrides over = new() { FinalAnswerPrompt = Orchestrations.MagenticPromptOverrides.FinalAnswerPrompt, TaskLedgerPlanPrompt = Orchestrations.MagenticPromptOverrides.TaskLedgerPlanPrompt, TaskLedgerFactsPrompt = Orchestrations.MagenticPromptOverrides.TaskLedgerFactsPrompt };
        //-------------------  Magentic Group workflow  -------------------
        Workflow workflow = new MagenticWorkflowBuilder(_managerAgent).AddParticipants(_evidenceCollectorAgent, _adversarialAgent, _researcherAgent, _finalReportWriterAgent) // Added reporting agent back in
                .WithName("ForensicsInvestigationTeamWorkflow")
                .WithDescription("A powerful manager coordinates the investigation team and monitors the activities and progress of the evidence collector, adversarial analyst, and researcher.")
                .RequirePlanSignoff(false)
                .WithPromptOverrides(over)
                // Only the report writer is the team's designated output source; the intermediate
                // participants are working voices, not operator-visible artifacts.
                .WithOutputFrom(_finalReportWriterAgent)
                .WithMaxRounds(15)
                .WithMaxResets(3)
                .WithMaxStalls(2)
                .Build();



        return workflow;
    }








    /// <summary>
    ///     Constructs and initializes the core workflow for the orchestration process.
    /// </summary>
    /// <remarks>
    ///     This method is marked as experimental and may be subject to changes or removal in future versions.
    /// </remarks>
    /// <returns>
    ///     A <see cref="Workflow" /> instance representing the constructed workflow.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown if the workflow cannot be constructed due to invalid state or configuration.
    /// </exception>
    /// <seealso cref="WorkflowBase" />
    /// <seealso cref="IOrchestration" />
    [Experimental("MAAI001")]
    private async Task<Workflow> BuildWorkflow(CancellationToken cancellationToken)
    {
        Throw.IfNull(_theCoreAgent);
        Throw.IfNull(_safetyAgent);
        Throw.IfNull(_theCoreSession);

        // ── Construct NON-Agent executors ────────────────────────────────────────────────────

        ExecutorCollection executors = _executorFactory.CreateAllExecutors();

        // ── Build sub-workflow ──────────────────────────────────────────────────────────────────
        // The Magentic team is a bounded context behind a port: SubWorkflowExecutor owns the sub-run's
        // start order (objective first, then the turn token that drives it), its event projection, and
        // its disposal, so the parent graph only ever sees a ChatMessage objective in and a ChatMessage
        // report out. Binding the sub-workflow directly as a parent executor instead lets the parent's
        // routing decide when the sub-run is driven, which is what left the team with an empty task.
        Workflow evidenceGatheringWorkflow = BuildEvidenceGatheringSubWorkflow();
        SubWorkflowExecutor subWorkflowExecutor = new(evidenceGatheringWorkflow, _reporter);

        ExecutorBinding safetyAgentBinding = _safetyAgent.BindAsExecutor(true);

        // ── Create agent executors ─────────────────────────────────────────────────────────────
        // The Core agent with a persistent session serves the direct-answer branch only. The
        // session's Chat-mode transcript is the only durable conversation in the graph.
        DirectAnswerExecutor directAnswerAgentExec = new(_theCoreAgent, _theCoreSession, _reporter);



        // ── Compose the switch-based routing graph ─────────────────────────────────────────
        // First stop: provenance gate (fail-closed), then the Safety gate. Rejected
        // messages yield a user-visible notice and end here — they never reach a model.
        WorkflowBuilder builder = new(executors.ProvenanceGateExecutor);

        // WIP: Research combinining multiple safety checks into a single step for efficiency
        builder.AddEdge<ChatMessage>(executors.ProvenanceGateExecutor, executors.SafetyExecutor, ProvenanceGatePassed); // only validated messages continue
        builder.AddEdge<ChatMessage>(executors.SafetyExecutor, executors.SafetyReviewExecutor, SafetyReviewRequired); // flagged or unverdict messages are held for review; the review notice is the terminal output
        builder.AddEdge<ChatMessage>(executors.SafetyExecutor, executors.WhiteListExecutor, SafetyApproved); // WIP: approved messages continue to the whitelist
        builder.AddEdge<ChatMessage>(executors.WhiteListExecutor, executors.PatternCheckExecutor, WhiteListNotSuppressed); // WIP: a whitelisted signal is logged and dead-ends; only non-suppressed signals continue
        builder.AddEdge(executors.PatternCheckExecutor, executors.SecurityGate); // Check whitelist for pattern - Operator created list to ignore
        builder.AddEdge<ChatMessage>(executors.SecurityGate, executors.ChatTypeRouterExecutor, ProvenanceGatePassed); // message passed the model-boundary integrity re-check; null (quarantined) dead-ends

        /* -- ------- Chat-type routing -------------------------
         *
         * ChatTypeRouterExecutor
         * selects the branch deterministically from the host-stamped chat type (no model contact), so a
         * non-investigation message can never fall into case creation and an investigation request can
         * never be silently answered from memory. A null return (missing/unrecognised type) dead-ends.
         */
        builder.AddEdge<ChatMessage>(executors.ChatTypeRouterExecutor, directAnswerAgentExec, ChatTypeRouterExecutor.RoutesTo(nameof(ChatType.Chat))); // TheCore direct answer branch
        builder.AddEdge<ChatMessage>(executors.ChatTypeRouterExecutor, executors.NewCaseExecutor, ChatTypeRouterExecutor.RoutesTo(nameof(ChatType.Investigation))); // Investigation branch

        // -- ------- Investigate Branch -------------------------
        // The edge between case creation and classification is typed: only a ClassificationRequest crosses
        // it, so an operator status line can never be dispatched to the classifier as work.
        builder.AddEdge<ClassificationRequest>(executors.NewCaseExecutor, executors.SignalClassifierExecutor, null) // The classifier generates a structured objective from the typed signal handoff.
                .AddEdge<InvestigationObjective>(executors.SignalClassifierExecutor, subWorkflowExecutor, null) // Next step: the adapter runs the evidence-gathering team on the validated objective
                .AddEdge(subWorkflowExecutor, executors.PersistEvidenceExecutor); // WIP: Evidence persistence after sub-workflow completion






        builder.WithName("TheCoreWorkflow").WithDescription("The main investigation and case management workflow");

        // Workflow spans (build, session, run, executor, edge group, message) are off by default in the
        // workflow framework. Point them at the SentinelCore source so the host's tracer provider
        // exports them alongside the agent spans emitted by SentinelAgentFactory.
        //  builder.WithOpenTelemetry(activitySource: SentinelCoreDiagnostics.SharedActivitySource);

        // ── Register output sources ─────────────────────────────────────────────────────────
        // MAF only surfaces yielded values from executors registered via WithOutputFrom;
        // without this registration no executor output ever reaches the WorkflowOutputEvent stream.
        // Every executor step in the graph is registered. Only notices yielded by the executor envelope
        // reach the UI: both MAF auto-yield and auto-send are disabled (ExecutorOutputPolicy), the
        // envelope sends a Continue payload along the typed edges, and YieldOutputAsync calls surface.
        builder.WithOutputFrom(executors.ProvenanceGateExecutor, executors.SafetyExecutor, executors.SafetyReviewExecutor, executors.PatternCheckExecutor, executors.WhiteListExecutor, executors.SecurityGate, executors.ChatTypeRouterExecutor, executors.SignalClassifierExecutor, executors.NewCaseExecutor, subWorkflowExecutor, executors.PersistEvidenceExecutor, directAnswerAgentExec);

        Workflow flow = builder.Build();

        // For debug purposes
        await VisualizeWorkflowAsync(flow, cancellationToken).ConfigureAwait(false);

        return flow;

    }








    [Experimental("MAAI001")]
    private async Task CreateAgentsAsync(CancellationToken token)
    {


        // ── Build main workflow agents ─────────────────────────────────────────────────────────

        _theCoreAgent = await _agentFactory.CreateAgentAsync(AgentPreset.CoreAgent, token);

        _safetyAgent = await _agentFactory.CreateAgentAsync(AgentPreset.SafetyAgent, token);

        _theCoreSession = await _theCoreAgent.CreateSessionAsync(token);

        // ── Build MAG sub-workflow agents ─────────────────────────────────────────────────────


        _managerAgent = await _agentFactory.CreateAgentAsync(AgentPreset.ManagerAgent, "ManagerCoordinator", "Coordinates the investigation team and monitors progress", AgentToolSelection.None);
        _evidenceCollectorAgent = await _agentFactory.CreateAgentAsync(AgentPreset.EvidenceCollectorRole, "EvidenceCollector", "Collects evidence for the investigation", AgentInstructionConstants.TEAM_MEMBER_INSTRUCTIONS);
        _adversarialAgent = await _agentFactory.CreateAgentAsync(AgentPreset.AdversarialAgent, "AdversarialAnalyst", "The challenger of the collected evidence", AgentInstructionConstants.TEAM_MEMBER_INSTRUCTIONS);
        _researcherAgent = await _agentFactory.CreateAgentAsync(AgentPreset.WorkerAgent, "Researcher", "Conducts research related to the investigation and fact checker.", AgentInstructionConstants.TEAM_MEMBER_INSTRUCTIONS);
        _finalReportWriterAgent = await _agentFactory.CreateAgentAsync(AgentPreset.ReportWriterAgent, "CaseReportAuthor", "Aggregates the results from all workers and generates the final case report.", AgentInstructionConstants.AGGREGATOR_INSTRUCTIONS);

        //Participants must be verified and created before the sub-workflow is built. The sub-workflow is built here, but it is not executed directly. Instead, it is added to the parent workflow as a sub-workflow executor. This allows the parent workflow to manage the execution of the sub-workflow and handle its outputs appropriately.
        Throw.IfNull(_managerAgent);
        Throw.IfNull(_evidenceCollectorAgent);
        Throw.IfNull(_adversarialAgent);
        Throw.IfNull(_researcherAgent);
        Throw.IfNull(_finalReportWriterAgent);



        _reporter.ReportInfo("Agent profiles constructed.");
        _theCoreWorkflow = await BuildWorkflow(token);
        Throw.IfNull(_theCoreAgent);
        _isInitialized = true;
    }








    /// <summary>
    ///     Lazily initializes every agent the workflow needs on first use, avoiding the sync-over-async deadlocks that
    ///     occur when building agents in the constructor.
    /// </summary>
    /// <remarks>
    ///     Initialization is serialized by <see cref="_initializationGate" /> so concurrent executions cannot create
    ///     duplicate agents, and the whole creation sequence is bounded by
    ///     <see cref="WorkflowBase.AgentInitializationTimeout" /> so an
    ///     unresponsive provider or tool server cannot stall execution. Failures are reported and rethrown so the caller
    ///     can surface a meaningful error instead of failing later with a <see cref="NullReferenceException" />.
    /// </remarks>
    /// <param name="token">A <see cref="CancellationToken" /> to observe while initializing.</param>
    /// <returns>A task that represents the asynchronous initialization operation.</returns>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="token" /> is cancelled.</exception>
    [Experimental("MAAI001")]
    private async Task EnsureAgentInitializedAsync(CancellationToken token)
    {
        if (_agentInitialized)
        {
            return;
        }

        await _initializationGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (_agentInitialized)
            {
                return;
            }

            await CreateAgentsAsync(token).WaitAsync(AgentInitializationTimeout, token).ConfigureAwait(false);

            _agentInitialized = true;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Caller cancellation is not an initialization failure, so it propagates without being reported.
            throw;
        }
        catch (Exception e)
        {
            this.ReportExecutionFailure("Failed to initialize the custom group workflow agents.", e);
            throw;
        }
        finally
        {
            _initializationGate.Release();
        }
    }








    /// <summary>
    ///     Reports a workflow execution exception through the system reporter.
    /// </summary>
    /// <param name="ex">The exception that occurred during execution.</param>
    private void HandleExecutionException(Exception ex)
    {
        _reporter.ReportError("An exception occurred during workflow execution.", ex);
    }








    /// <summary>
    ///     Condition for the provenance edges (the entry gate and the model-boundary integrity re-check). Both
    ///     executors return the message when validation passes and <see langword="null" /> when the message was
    ///     rejected and quarantined, so only non-null output continues; rejected messages dead-end.
    /// </summary>
    /// <param name="output">The output produced by a provenance-validating executor.</param>
    /// <returns><c>true</c> when the message was validated and may proceed.</returns>
    private static bool ProvenanceGatePassed(object? output) => output is not null;








    /// <summary>
    ///     Condition for the safety gate's approval edge. The gate stamps every message it evaluates with its verdict,
    ///     so only a message explicitly marked as allowed may continue down the processing branch.
    /// </summary>
    /// <param name="output">The output produced by <see cref="SafetyExecutor" />.</param>
    /// <returns><see langword="true" /> when the safety gate approved the message.</returns>
    private static bool SafetyApproved(object? output) =>
            output is ChatMessage message && string.Equals(message.GetMetaTagByKey(SentinelChatMessageExtensions.SafetyVerdictKey), bool.TrueString, StringComparison.OrdinalIgnoreCase);








    /// <summary>
    ///     Condition for the safety gate's review edge. Any message the gate did not explicitly approve — including one
    ///     that never received a verdict — is routed to review, so the gate fails closed instead of dead-ending the run
    ///     and dropping the user's request without a response.
    /// </summary>
    /// <param name="output">The output produced by <see cref="SafetyExecutor" />.</param>
    /// <returns><see langword="true" /> when the message must be held for review.</returns>
    private static bool SafetyReviewRequired(object? output) => output is ChatMessage && !SafetyApproved(output);








    /// <summary>
    ///     Validates that the provided workflow instance is not null.
    /// </summary>
    /// <param name="workflow">The Workflow to validate.</param>
    /// <exception cref="InvalidOperationException">Thrown when the workflow is null and cannot be built.</exception>
    private static void ValidateWorkflow(Workflow workflow)
    {
        if (workflow is null)
        {
            throw new InvalidOperationException("Workflow could not be built.");
        }
    }








    /// <summary>
    ///     Creates Graphviz representations of the workflow and saves them to files.
    /// </summary>
    /// <param name="workflow">The workflow to visualize.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken" /> to observe while waiting for the task to complete.</param>
    [Temporary("This method is temporary and should be removed before release.")]
    private async Task VisualizeWorkflowAsync(Workflow workflow, CancellationToken cancellationToken)
    {
        string flow = workflow.ToDotString();
        try
        {
            string path = "f:\\Solutions\\SentinelCore\\SentinelCore\\projects\\SentinelCore.Orchestrations\\Workflows\\workflow.dot";
            await File.WriteAllTextAsync(path, flow, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Failed to write workflow.dot: {ex.Message}");
        }
    }








    /// <summary>
    ///     Wraps the run's event stream so the <see cref="StreamingRun" /> and its cancellation source are
    ///     disposed when the caller finishes enumerating, releasing the workflow for subsequent runs. Every
    ///     observed event is recorded in the run tracker so a stalled, halted, cancelled, or output-less run
    ///     can be reported with a snapshot of where it stopped, following the same reporting conventions as
    ///     the other orchestrations. UI-facing event reporting remains exactly once with the consumer
    ///     through the unified <see cref="IWorkflowEventProcessor" /> pipeline; the wrapper adds only the
    ///     development pathways: every event is appended to the workflow event log and streamed agent
    ///     contents are echoed to the console.
    /// </summary>
    /// <param name="run">The streaming run to watch.</param>
    /// <param name="runTracker">The tracker recording the run's lifecycle.</param>
    /// <param name="executionCts">The linked cancellation source backing the run's token.</param>
    /// <param name="callerToken">The caller's cancellation token, used to distinguish user cancellation from budget expiry.</param>
    /// <returns>The workflow event stream.</returns>
    private async IAsyncEnumerable<WorkflowEvent> WatchWorkflowStreamAsync(StreamingRun run, WorkflowRunTracker runTracker, CancellationTokenSource executionCts, [EnumeratorCancellation] CancellationToken callerToken)
    {
        IAsyncEnumerator<WorkflowEvent> stream = run.WatchStreamAsync(false, executionCts.Token).GetAsyncEnumerator(callerToken);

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
                        throw new SentinelCoreExecutionException($"The workflow did not finish within its {ExecutionTimeout.TotalMinutes:0}-minute execution budget and was cancelled.", oce);
                    }

                    runTracker.RecordEvent(currentEvent);

                    // Development pathways restored on the active streaming path: append every event to
                    // the workflow event log and echo streamed agent contents to the console.
                    // LogWorkflowEventToFileAsync swallows its own logging failures, so a logging fault
                    // can never break event streaming.
                    await LogWorkflowEventToFileAsync(currentEvent, executionCts.Token).ConfigureAwait(false);

                    if (currentEvent is AgentResponseUpdateEvent streamedContent)
                    {
                        LogAIContents(streamedContent.ExecutorId, streamedContent.Update.Contents);
                    }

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
            // Flush and release the run's event log writer, then drop the streaming accumulators so a
            // re-used workflow instance does not retain every response buffer from this run.
            CloseWorkflowEventLog();
            _eventProcessor?.ResetEventAccumulators();

            // Dispose the linked CTS only after the stream and the run are disposed, so nothing still
            // referencing the run's token can observe a disposed source.
            executionCts.Dispose();
        }
    }








    /// <summary>
    ///     Condition for the whitelist edge. The whitelist gate returns the message when the signal is not
    ///     whitelisted and <see langword="null" /> when the operator has declared it benign, so a suppressed
    ///     signal dead-ends instead of opening a case.
    /// </summary>
    /// <param name="output">The output produced by <see cref="WhiteListExecutor" />.</param>
    /// <returns><c>true</c> when the signal was not suppressed and may proceed.</returns>
    private static bool WhiteListNotSuppressed(object? output) => output is not null;
}
