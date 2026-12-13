// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         TheCoreWorkflow.cs
// Author: Kyle L. Crowder
// Build Num:  121202



#pragma warning disable MAAI001
using MSPromptOverrides = Microsoft.Agents.AI.Workflows.MagenticPromptOverrides;
#pragma warning restore MAAI001
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

using Microsoft.Extensions.Logging;

using SentinelCore.CaseFlowEngine.Infrastructure;
using SentinelCore.CaseFlowEngine.Lifecycle;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Agents;
using SentinelCore.Orchestrations.Agents.AgentPresets;
using SentinelCore.Orchestrations.Application;
using SentinelCore.Orchestrations.Exceptions;
using SentinelCore.Orchestrations.Infrastructure.DependencyInjection;
using SentinelCore.Orchestrations.Models;
using SentinelCore.Orchestrations.Orchestrations;
using SentinelCore.Orchestrations.Services;
using SentinelCore.Orchestrations.Workflows.Executors;

using SentinelChatMessageExtensions = SentinelCore.Orchestrations.Models.ChatMessageExtensions;




namespace SentinelCore.Orchestrations.Workflows;





/// <summary>
///     Orchestrates the core multi-agent workflow that classifies incoming signals and routes them to appropriate
///     executors, coordinating agents, safety checks, evidence gathering, and escalation.
/// </summary>
/// <remarks>
///     Sealed orchestration that composes agent and non-agent executors, builds a MAG-based
///     evidence-gathering sub-workflow. Use BuildWorkflow asynchronously to construct
///     the Workflow and ExecuteAsync to run it with a ChatMessage; execution produces WorkflowEvent entries and may return
///     a WorkflowExecutionResult. Constructor enforces required dependencies via constructor injection and throws on null
///     arguments.
/// </remarks>
public sealed class TheCoreWorkflow : WorkflowBase, IOrchestration
{


    // TheCore and sub-workflow agents (initialized once via InitializeAsync)
    private AIAgent? _adversarialAgent;


    private readonly ISentinelAgentFactory _agentFactory;
    private AIAgent _classifierAgent;
    private ICaseFlowEngine _engine;

    private IWorkflowEventProcessor _eventProcessor;
    private AIAgent? _evidenceCollectorAgent;
    private readonly IExecutorFactory _executorFactory;
    private AIAgent? _finalReportWriterAgent;
    private volatile bool _initialized;
    private AIAgent? _managerAgent;
    private AIAgent? _researcherAgent;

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
    public TheCoreWorkflow(ISystemReporter systemReporter, ICaseFlowEngine engine, ISentinelAgentFactory agentFactory, IExecutorFactory executorFactory, IWorkflowEventProcessor eventProcessor) : base(systemReporter, eventProcessor)
    {
        Throw.IfNull(systemReporter);
        Throw.IfNull(agentFactory);
        Throw.IfNull(executorFactory);
        Throw.IfNull(engine);
        _engine = engine;
        _eventProcessor = eventProcessor;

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
    ///     Executes the core workflow asynchronously, producing a stream of workflow events.
    /// </summary>
    /// <param name="input">The input message required to execute the workflow.</param>
    /// <param name="token">A cancellation token to observe while waiting for the task to complete.</param>
    /// <returns>
    ///     An asynchronous enumerable of <see cref="WorkflowEvent" /> representing the events produced during the workflow
    ///     execution,
    ///     or <c>null</c> if the workflow could not be executed.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="input" /> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the workflow is not initialized. Ensure <see cref="InitializeAsync" /> is called before invoking this
    ///     method.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    ///     Thrown when the operation is canceled via the provided <paramref name="token" /> or due to internal execution
    ///     timeouts.
    /// </exception>
    /// <exception cref="SentinelCoreExecutionException">
    ///     Thrown when the workflow fails to start within the allocated execution budget.
    /// </exception>
    public async Task<IAsyncEnumerable<WorkflowEvent>?> ExecuteStreamingAsync(ChatMessage input, CancellationToken token)
    {
        Throw.IfNull(input);

        CancellationTokenSource executionCts = CancellationTokenSource.CreateLinkedTokenSource(token);
        Run run = null!;
        try
        {

            Workflow theCoreWorkflow = _theCoreWorkflow ?? throw new InvalidOperationException($"{nameof(TheCoreWorkflow)} is not initialized. Call {nameof(InitializeAsync)} before {nameof(ExecuteStreamingAsync)}.");

            run = await InProcessExecution.RunAsync(theCoreWorkflow, input, cancellationToken: executionCts.Token).AsTask().WaitAsync(token).ConfigureAwait(false);
            //      await run.TrySendMessageAsync(new TurnToken(true)).AsTask().WaitAsync(token);


            //       await run.RunToCompletionAsync(CallBackMethod);
            RunStatus stats = await run.GetStatusAsync(executionCts.Token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // The caller (or app shutdown) cancelled; cancellation propagates unchanged (executor-egress
            // contract I6). Cancelling the watch token only detaches the watcher, so the run itself is
            // stopped explicitly here — otherwise agents keep working after the caller has given up.
            //      await StopRunAsync(run).ConfigureAwait(false);
            throw;
        }
        catch (OperationCanceledException oce) when (executionCts.IsCancellationRequested)
        {
            // Only the shared budgets (RunStartupTimeout / ExecutionTimeout) can cancel the linked source
            // without the caller's token, so report the stall before surfacing a descriptive failure.
            throw new SentinelCoreExecutionException("Failed to start the workflow within its budget.", oce);
        }
        catch (Exception ex)
        {
            // Disposal is owned by the finally block; the catch only enriches the failure.
            throw new SentinelCoreExecutionException("Failed to execute the workflow.", ex);
        }
        finally
        {
            executionCts.Dispose();
        }

        if (token.IsCancellationRequested)
        {
            // WatchStreamAsync ends the stream without an exception when cancellation is requested, and
            // ending the watcher does not end the execution. Stop the run and surface the cancellation.
            //     await StopRunAsync(run).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
        }

        return null;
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


        try
        {

            await CreateAgentsAsync(cancellationToken).WaitAsync(AgentInitializationTimeout, cancellationToken).ConfigureAwait(false);

            _initialized = true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Caller cancellation is not an initialization failure, so it propagates without being reported.
            throw;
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



        MSPromptOverrides over = new()
        {
            TaskLedgerFactsPrompt = MagPromptOverrides.TaskLedgerFactsPrompt,
            TaskLedgerFactsUpdatePrompt = MagPromptOverrides.TaskLedgerFactsUpdatePrompt,
            TaskLedgerFullPrompt = MagPromptOverrides.TaskLedgerFullPrompt,
            TaskLedgerPlanPrompt = MagPromptOverrides.TaskLedgerPlanPrompt,
            TaskLedgerPlanUpdatePrompt = MagPromptOverrides.TaskLedgerPlanUpdatePrompt,
            ProgressLedgerPrompt = MagPromptOverrides.ProgressLedgerPrompt,
            FinalAnswerPrompt = MagPromptOverrides.FinalAnswerPrompt
        };
        //-------------------  Magentic Group workflow  -------------------
        Workflow workflow = new MagenticWorkflowBuilder(_managerAgent).AddParticipants(_evidenceCollectorAgent, _adversarialAgent, _researcherAgent, _finalReportWriterAgent) // Added reporting agent back in
                .WithName("ForensicsInvestigationTeamWorkflow")
                .WithDescription("A powerful manager coordinates the investigation team and monitors the activities and progress of the evidence collector, adversarial analyst, and researcher.")
                .RequirePlanSignoff(false)
                .WithPromptOverrides(over)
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
        // start order (the case-bound request that initiates the team), its event projection, and
        // its disposal, so the parent graph only ever sees a ClassificationRequest in and a ChatMessage
        // report out. Binding the sub-workflow directly as a parent executor instead lets the parent's
        // routing decide when the sub-run is driven, which is what left the team with an empty task.
        Workflow evidenceGatheringWorkflow = BuildEvidenceGatheringSubWorkflow();
        SubWorkflowExecutor subWorkflowExecutor = new(evidenceGatheringWorkflow, _reporter, _eventProcessor);

        SignalClassifierExecutor classifierExecutor = new(_classifierAgent, _reporter, _engine);


        // ── Create agent executors ─────────────────────────────────────────────────────────────
        // The Core agent with a persistent session serves the direct-answer branch only. The
        // session's Chat-mode transcript is the only durable conversation in the graph.
        DirectAnswerExecutor directAnswerAgentExec = new(_theCoreAgent, _theCoreSession, _reporter);



        // ── Compose the switch-based routing graph ─────────────────────────────────────────
        // First stop: provenance gate (fail-closed), then the Safety gate. Rejected
        // messages yield a user-visible notice and end here — they never reach a model.
        WorkflowBuilder builder = new(executors.ProvenanceGateExecutor);
        builder.AddEdge<ChatMessage>(executors.ProvenanceGateExecutor, executors.SecurityGate, ProvenanceGatePassed); // only validated messages continue
        /* -- ------- Chat-type routing -------------------------
         *
         * ChatTypeRouterExecutor
         * selects the branch deterministically from the host-stamped chat type (no model contact), so a
         * non-investigation message can never fall into case creation and an investigation request can
         * never be silently answered from memory. A null return (missing/unrecognised type) dead-ends.
         */
        builder.AddEdge<ChatMessage>(executors.SecurityGate, executors.ChatTypeRouterExecutor, ProvenanceGatePassed); // message passed the model-boundary integrity re-check; null (quarantined) dead-ends
        builder.AddEdge<ChatMessage>(executors.ChatTypeRouterExecutor, directAnswerAgentExec, ChatTypeRouterExecutor.RoutesTo(nameof(ChatType.Chat))); // TheCore direct answer branch
        builder.AddEdge<ChatMessage>(executors.ChatTypeRouterExecutor, classifierExecutor, ChatTypeRouterExecutor.RoutesTo(nameof(ChatType.Investigation))); // Investigation branch

        // -- ------- Investigate Branch -------------------------
        // Case creation runs first so the case exists before the safety gate evaluates the signal.
        // The safety gate stamps safety metadata on the message; the status router then maps that
        // metadata to a case status via the case flow engine. Only after routing does the evidence-
        // gathering team receive the case-bound objective.
        builder.AddEdge(classifierExecutor, executors.SafetyExecutor, null); // case-backed safety evaluation
        builder.AddEdge(executors.SafetyExecutor, executors.CaseStatusRouterExecutor, null); // map safety metadata to case status
        builder.AddEdge(executors.CaseStatusRouterExecutor, subWorkflowExecutor, null); // The adapter runs the evidence-gathering team on the case-bound signal handoff.
        builder.AddEdge(subWorkflowExecutor, executors.PersistReportExecutor, null);
        builder.WithName("TheCoreWorkflow").WithDescription("The main investigation and case management workflow");

        // ── Register output sources ─────────────────────────────────────────────────────────
        // MAF only surfaces yielded values from executors registered via WithOutputFrom;
        // without this registration no executor output ever reaches the WorkflowOutputEvent stream.
        // Every executor step in the graph is registered. Only notices yielded by the executor 
        builder.WithOutputFrom(executors.ProvenanceGateExecutor, executors.SecurityGate, executors.ChatTypeRouterExecutor, classifierExecutor, executors.SafetyExecutor, executors.CaseStatusRouterExecutor, subWorkflowExecutor, executors.PersistReportExecutor, directAnswerAgentExec);


        Workflow flow = builder.Build();

        // For debug purposes
        await VisualizeWorkflowAsync(flow, cancellationToken).ConfigureAwait(false);

        return flow;

    }








    private ExternalResponse? CallBackMethod(WorkflowEvent evt)
    {


        _eventProcessor.ProcessEvent(evt);




        return null;
    }








    [Experimental("MAAI001")]
    private async Task CreateAgentsAsync(CancellationToken token)
    {


        // ── Build main workflow agents ─────────────────────────────────────────────────────────
        // Long term context enriched with extended knowledge and memory is the Core agent's persistent session.
        _theCoreAgent = await _agentFactory.CreateAgentAsync(AgentPreset.CoreAgent, token);

        _theCoreSession = await _theCoreAgent.CreateSessionAsync(token);

        // ── Build MAG sub-workflow agents ─────────────────────────────────────────────────────

        _classifierAgent = await _agentFactory.CreateAgentAsync(AgentPreset.ClassifierAgent, "SignalClassifier", "Classifies the signal and produces an investigation objective", AgentInstructionConstants.SENTINELCORE_OBJECTIVE_GEN);
        _managerAgent = await _agentFactory.CreateAgentAsync(AgentPreset.ManagerAgent, "ManagerCoordinator", "Coordinates the investigation team and monitors progress", AgentInstructionConstants.MAG_MANAGER_INSTRUCTIONS);
        _evidenceCollectorAgent = await _agentFactory.CreateAgentAsync(AgentPreset.EvidenceCollectorRole, "EvidenceCollector", "Collects evidence for the investigation", AgentInstructionConstants.EVIDENCE_COLLECTOR);
        _adversarialAgent = await _agentFactory.CreateAgentAsync(AgentPreset.AdversarialAgent, "AdversarialAnalyst", "The challenger of the collected evidence", AgentInstructionConstants.ADVERSARIAL_AGENT);
        _researcherAgent = await _agentFactory.CreateAgentAsync(AgentPreset.WorkerAgent, "Researcher", "Conducts research related to the investigation and fact checker.", AgentInstructionConstants.TEAM_RESEARCHER);
        _finalReportWriterAgent = await _agentFactory.CreateAgentAsync(AgentPreset.AggregatorAgent, "CaseReportAuthor", "Aggregates the results from all workers and generates the final case report.", AgentInstructionConstants.AGGREGATOR_INSTRUCTIONS);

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
    private static bool ProvenanceGatePassed(object? output)
    {
        return output is not null;
    }








    /// <summary>
    ///     Condition for the safety gate's approval edge. The gate stamps every message it evaluates with its verdict,
    ///     so only a message explicitly marked as allowed may continue down the processing branch.
    /// </summary>
    /// <param name="output">The output produced by <see cref="SafetyExecutor" />.</param>
    /// <returns><see langword="true" /> when the safety gate approved the message.</returns>
    private static bool SafetyApproved(object? output)
    {
        return output is ChatMessage message && string.Equals(message.GetMetaTagByKey(SentinelChatMessageExtensions.SafetyVerdictKey), bool.TrueString, StringComparison.OrdinalIgnoreCase);
    }








    /// <summary>
    ///     Condition for the safety gate's review edge. Any message the gate did not explicitly approve — including one
    ///     that never received a verdict — is routed to review, so the gate fails closed instead of dead-ending the run
    ///     and dropping the user's request without a response.
    /// </summary>
    /// <param name="output">The output produced by <see cref="SafetyExecutor" />.</param>
    /// <returns><see langword="true" /> when the message must be held for review.</returns>
    private static bool SafetyReviewRequired(object? output)
    {
        return output is ChatMessage && !SafetyApproved(output);
    }








    /// <summary>
    ///     Stops and disposes a run whose caller has cancelled. Cancelling the token passed to
    ///     <see cref="StreamingRun.WatchStreamAsync(CancellationToken)" /> only ends the watcher, so the
    ///     run must be cancelled explicitly for the agents to stop working.
    /// </summary>
    /// <param name="run">The run to stop, or <c>null</c> when the run never started.</param>
    private async Task StopRunAsync(Run? run)
    {
        if (run is null)
        {
            return;
        }

        try
        {
            // DisposeAsync cancels the run and releases its resources; bound the wait so a run that
            // ignores cancellation cannot hold the caller (and the chat page) open indefinitely.
            await run.DisposeAsync().AsTask().WaitAsync(RunShutdownTimeout).ConfigureAwait(false);
        }
        catch (TimeoutException ex)
        {
            _reporter.ReportWarning($"The core workflow run did not stop within {RunShutdownTimeout.TotalSeconds:0} seconds of cancellation.", ex);
        }
        catch (Exception ex)
        {
            // Cleanup must not replace the cancellation the caller is already propagating.
            _reporter.ReportWarning("The core workflow run could not be stopped after cancellation.", ex);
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








    private static bool WhiteListNotSurpressed(object? output)
    {
        return output is not null;
    }








    private ExternalResponse? callbackMethodExternalResponse(Func<WorkflowEvent, CancellationToken, ExternalResponse?> callback)
    {
        if (callback == null)
        {
            return null;
        }

        // Intentionally no-op: this helper is currently unused.

        return null!;
    }
}
