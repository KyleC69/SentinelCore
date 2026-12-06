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

    private AIAgent? _evidenceCollectorAgent;
    private readonly IExecutorFactory _executorFactory;
    private AIAgent? _finalReportWriterAgent;

    // One lifecycle gate (ADR-0002): it serializes initialization AND execution. The graph is a
    // stateful singleton whose direct-answer branch owns a shared AgentSession, so concurrent runs
    // would interleave transcripts; initialization reuses the same gate so lifecycle stays a single
    // linear state machine (initialized flag → gate) instead of two competing mechanisms.
    private SemaphoreSlim _lifecycleGate = new(1, 1);
    private volatile bool _initialized;

    private AIAgent? _managerAgent;
    private AIAgent? _researcherAgent;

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
    /// <param name="executorFactory">
    ///     An instance of <see cref="IExecutorFactory" /> used to create the graph's non-agent executors.
    /// </param>
    /// <param name="loggerFactory">
    ///     An instance of <see cref="ILoggerFactory" /> used to create logger instances.
    /// </param>
    /// <exception cref="ArgumentNullException">
    ///     Thrown if any of the provided parameters are <c>null</c>.
    /// </exception>
    public TheCoreWorkflow(ISystemReporter systemReporter, ISentinelAgentFactory agentFactory, IExecutorFactory executorFactory, ILoggerFactory loggerFactory) : base(systemReporter, loggerFactory)
    {
        Throw.IfNull(systemReporter);
        Throw.IfNull(agentFactory);
        Throw.IfNull(executorFactory);
        Throw.IfNull(loggerFactory);

        _agentFactory = agentFactory;
        _executorFactory = executorFactory;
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
                                         TheCore workflow is the procedural heart of this application, a multi-agent and non-agent workflow that starts with a set of safeties, classifies an incoming signal and routes it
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

        // Single-flight execution guard (ADR-0002): the graph is a stateful singleton whose
        // direct-answer branch owns a shared AgentSession, so two concurrent runs would interleave
        // transcripts. The gate is held for the whole run and released when enumeration ends
        // (ownership transfers to the stream), or here on start failure.
        await _lifecycleGate.WaitAsync(token).ConfigureAwait(false);

        bool gateHeld = true;

        try
        {
            // Initialization is a precondition of this method, not a nullable-flow fact the
            // compiler can see; fail fast with a named error rather than passing null into MAF.
            Workflow theCoreWorkflow = _theCoreWorkflow ?? throw new InvalidOperationException($"{nameof(TheCoreWorkflow)} is not initialized. Call {nameof(InitializeAsync)} before {nameof(ExecuteStreamingAsync)}.");

            // Create a checkpoint manager to manage checkpoints
            CheckpointManager checkpointManager = CheckpointManager.CreateInMemory();


            StreamingRun run = await InProcessExecution.RunStreamingAsync(theCoreWorkflow, input, checkpointManager, cancellationToken: executionCts.Token).AsTask().WaitAsync(RunStartupTimeout, executionCts.Token).ConfigureAwait(false);

            // The workflow's executors receive the input directly from RunStreamingAsync, and no executor in
            // this graph accepts a TurnToken: agent turns happen inside handler bodies, and the one nested
            // run that needs a turn token (the evidence-gathering team) has it issued by SubWorkflowExecutor
            // after the objective is queued. Sending a TurnToken here always reports false, so none is sent.

            // Return a stream that disposes the run (and the linked CTS) when enumeration ends, because
            // MAF keeps exclusive ownership of the cached workflow instance until the run is disposed.
            // Gate ownership transfers to the stream; the base template releases the gate in its
            // terminal cleanup, after the CTS is disposed.
            gateHeld = false;
            return WatchRunStreamAsync(run, runTracker, executionCts, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // The caller (or app shutdown) cancelled before the run started; cancellation propagates
            // unchanged (executor-egress contract I6). Disposal is owned by the finally block.
            throw;
        }
        catch (OperationCanceledException oce) when (executionCts.IsCancellationRequested)
        {
            // Only the shared budgets (RunStartupTimeout / ExecutionTimeout) can cancel the linked source
            // without the caller's token, so report the stall before surfacing a descriptive failure.
            _reporter.ReportError(runTracker.BuildSnapshot("was cancelled because its startup or execution budget expired (stall cancellation)"), oce);
            throw new SentinelCoreExecutionException("Failed to start the workflow within its budget.", oce);
        }
        catch (Exception ex)
        {
            // Disposal is owned by the finally block; the catch only enriches the failure.
            throw new SentinelCoreExecutionException("Failed to execute the workflow.", ex);
        }
        finally
        {
            if (gateHeld)
            {
                _lifecycleGate.Release();
            }

            executionCts.Dispose();
        }
    }








    /// <summary>
    ///     Initializes agents and other resources required for workflow execution.
    ///     Should be called once before any calls to <see cref="ExecuteStreamingAsync" />.
    ///     Idempotent: repeated calls after a successful initialization return immediately
    ///     without rebuilding agents, so callers (e.g. <see cref="OrchestrationControl" />)
    ///     may safely invoke this before every execution.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    [Experimental("MAAI001")]
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_initialized)
        {
            return;
        }

        // One gate (ADR-0002): the volatile fast path above is a read-only hint; the gate is the
        // authority. No second lock — the lifecycle is a single linear state machine.
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_initialized)
            {
                return;
            }

            await CreateAgentsAsync(cancellationToken).WaitAsync(AgentInitializationTimeout, cancellationToken).ConfigureAwait(false);

            _initialized = true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Caller cancellation is not an initialization failure, so it propagates without being reported.
            throw;
        }
        catch (Exception e)
        {
            this.ReportExecutionFailure("Failed to initialize the core workflow agents.", e);
            throw;
        }
        finally
        {
            _lifecycleGate.Release();
        }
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
    ///     Thrown if any of the required agents (_managerAgent, _evidenceCollectorAgent, _adversarialAgent,
    ///     _researcherAgent, or _finalReportWriterAgent) are null.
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
        var workflow = new MagenticWorkflowBuilder(_managerAgent).AddParticipants(_evidenceCollectorAgent, _adversarialAgent, _researcherAgent, _finalReportWriterAgent) // Added reporting agent back in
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


        // ── Create agent executors ─────────────────────────────────────────────────────────────
        // The Core agent with a persistent session serves the direct-answer branch only. The
        // session's Chat-mode transcript is the only durable conversation in the graph.
        DirectAnswerExecutor directAnswerAgentExec = new(_theCoreAgent, _theCoreSession, _reporter);



        // ── Compose the switch-based routing graph ─────────────────────────────────────────
        // First stop: provenance gate (fail-closed), then the Safety gate. Rejected
        // messages yield a user-visible notice and end here — they never reach a model.
        WorkflowBuilder builder = new(executors.ProvenanceGateExecutor);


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
                .AddEdge<InvestigationAssignment>(executors.SignalClassifierExecutor, subWorkflowExecutor, null) // The adapter runs the evidence-gathering team on the case-attributed objective (ADR-0003)
                .AddEdge<InvestigationReport>(subWorkflowExecutor, executors.PersistEvidenceExecutor, null); // Case-attributed report crosses to persistence (ADR-0003)






        builder.WithName("TheCoreWorkflow").WithDescription("The main investigation and case management workflow");

        // Workflow spans (build, session, run, executor, edge group, message) are off by default in the
        // workflow framework. Point them at the SentinelCore source so the host's tracer provider
        // exports them alongside the agent spans emitted by SentinelAgentFactory.

        //TODO: needs proper gate and edge group names for the workflow framework to emit them as spans, then re-enable OpenTelemetry.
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
    }








    /// <summary>
    ///     Condition for the provenance edges (the entry gate and the model-boundary integrity re-check). Both
    ///     executors return the message when validation passes and <see langword="null" /> when the message was
    ///     rejected and quarantined, so only non-null output continues; rejected messages dead-end.
    /// </summary>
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
    ///     The noun this orchestration is named by in stall and budget reporting.
    /// </summary>
    protected override string RunSubject => "workflow";








    /// <summary>
    ///     Development pathways on the active streaming path: append every event to the workflow event
    ///     log and echo streamed agent contents to the console. LogWorkflowEventToFileAsync swallows its
    ///     own logging failures, so a logging fault can never break event streaming.
    protected override async Task ObserveRunEventAsync(WorkflowEvent workflowEvent, CancellationToken token)
    {
        await LogWorkflowEventToFileAsync(workflowEvent, token).ConfigureAwait(false);

        if (workflowEvent is AgentResponseUpdateEvent streamedContent)
        {
            LogAIContents(streamedContent.ExecutorId, streamedContent.Update.Contents);
        }
    }








    /// <summary>
    ///     Terminal cleanup: flush and release the run's event log writer, drop the streaming
    ///     accumulators so a re-used workflow instance does not retain response buffers, and release the
    ///     single-flight execution gate last so the shared AgentSession stays protected for the full
    ///     lifetime of the run and its event stream (ADR-0002).
    /// </summary>
    protected override void OnRunStreamEnded()
    {
        CloseWorkflowEventLog();
        _eventProcessor?.ResetEventAccumulators();
        _lifecycleGate.Release();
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
