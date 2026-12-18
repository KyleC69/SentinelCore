// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         TheCoreWorkflow.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

using Microsoft.Extensions.Options;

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
using SentinelCore.Orchestrations.Services;
using SentinelCore.Orchestrations.Workflows.Executors;

using SentinelChatMessageExtensions = SentinelCore.Orchestrations.Models.ChatMessageExtensions;




namespace SentinelCore.Orchestrations.Workflows;





/// <summary>
///     Represents the core workflow of the SentinelCore application, serving as the procedural heart of the system.
///     This workflow is designed to handle complex scenarios through a structured, multi-agent and non-agent approach.
///     It begins with a set of safeties, classifies incoming signals, and routes them to the appropriate executor
///     based on the classification result. The workflow ensures efficient management of tasks such as investigation,
///     direct answers, safety concerns, and escalation to human operators.
/// </summary>
/// <remarks>
///     TheCoreWorkflow integrates various components such as system reporters, case flow engines, agent factories,
///     executor factories, and workflow event processors to provide a robust orchestration mechanism.
///     It is a critical component for managing the core functionality of the system.
/// </remarks>
public sealed class TheCoreWorkflow : WorkflowBase, IOrchestration
{


    // TheCore and sub-workflow agents (initialized once via InitializeAsync)
    private AIAgent? _adversarialAgent;


    private readonly ISentinelAgentFactory _agentFactory;
    private AIAgent? _classifierAgent;
    private ICaseFlowEngine _engine;

    private AIAgent? _evidenceCollectorAgent;
    private readonly IExecutorFactory _executorFactory;
    private AIAgent? _finalReportWriterAgent;
    private volatile bool _initialized;
    private AIAgent? _managerAgent;
    private readonly IOptionsMonitor<OrchestrationOptions> _orchestrationOptions;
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
    /// <param name="engine">
    ///     An instance of <see cref="ICaseFlowEngine" /> representing the case flow engine for managing workflow lifecycles.
    /// </param>
    /// <param name="agentFactory">
    ///     An instance of <see cref="ISentinelAgentFactory" /> used to create agents for the workflow.
    /// </param>
    /// <param name="executorFactory">
    ///     An instance of <see cref="IExecutorFactory" /> used to create the graph's non-agent executors.
    /// </param>
    /// <param name="eventProcessor">
    ///     An instance of <see cref="IWorkflowEventProcessor" /> responsible for processing workflow events.
    /// </param>
    /// <param name="orchestrationOptions">
    ///     An instance of <see cref="IOptionsMonitor{TOptions}" /> for monitoring changes in
    ///     <see cref="OrchestrationOptions" />.
    /// </param>
    /// <exception cref="ArgumentNullException">
    ///     Thrown if any of the provided parameters are <c>null</c>.
    /// </exception>
    public TheCoreWorkflow(ISystemReporter systemReporter, ICaseFlowEngine engine, ISentinelAgentFactory agentFactory, IExecutorFactory executorFactory, IWorkflowEventProcessor eventProcessor, IOptionsMonitor<OrchestrationOptions> orchestrationOptions) : base(systemReporter, eventProcessor, (orchestrationOptions ?? throw new ArgumentNullException(nameof(orchestrationOptions))).CurrentValue)
    {
        Throw.IfNull(systemReporter);
        Throw.IfNull(agentFactory);
        Throw.IfNull(executorFactory);
        Throw.IfNull(engine);
        _engine = engine;
        _orchestrationOptions = orchestrationOptions;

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
    ///     Executes the initialized core workflow and returns its event stream.
    /// </summary>
    /// <remarks>Execution is also cancelled when its configured time budget expires.</remarks>
    /// <param name="input">The message to process.</param>
    /// <param name="token">The token used to cancel execution.</param>
    /// <returns>An asynchronous stream of workflow events, or <c>null</c> if no stream is available.</returns>
    /// <exception cref="InvalidOperationException">The core workflow has not been initialized.</exception>
    /// <exception cref="SentinelCoreExecutionException">Workflow execution fails or exceeds its execution time budget.</exception>
    public async Task<IAsyncEnumerable<WorkflowEvent>?> ExecuteStreamingAsync(ChatMessage input, CancellationToken token)
    {
        Throw.IfNull(input);

        Workflow theCoreWorkflow = _theCoreWorkflow ?? throw new InvalidOperationException($"{nameof(TheCoreWorkflow)} is not initialized. Call {nameof(InitializeAsync)} before {nameof(ExecuteStreamingAsync)}.");

        CancellationTokenSource executionCts = CancellationTokenSource.CreateLinkedTokenSource(token);
        Run run;
        try
        {
            // Bound the whole run so a stalled provider or executor cannot hold the caller open indefinitely.
            executionCts.CancelAfter(ExecutionTimeout);

            run = await InProcessExecution.RunAsync(theCoreWorkflow, input, cancellationToken: executionCts.Token).AsTask().ConfigureAwait(false);

            RunStatus status = await run.GetStatusAsync(token);
            Debug.WriteLine(status.ToString());


            //Process ALL the events once the run ends, since the run is non-streaming and all events are captured in run.OutgoingEvents.
            //This is fine for a headless environment.
            foreach (WorkflowEvent evt in run.OutgoingEvents)
            {
                this.ProcessResults(evt);
            }

            if (status == RunStatus.Idle)
            {
                Debug.WriteLine($"Workflow run {run.SessionId} completed.");
            }
            else
            {
                Debug.WriteLine("The workflow has ended in an unexpected state. Check previous events for warning/errors/");
            }


        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // The caller (or app shutdown) cancelled; cancellation propagates unchanged (executor-egress contract I6).
            executionCts.Dispose();
            throw;
        }
        catch (OperationCanceledException oce) when (executionCts.IsCancellationRequested)
        {
            // Only the shared budget can cancel the linked source without the caller's token, so report the stall
            // before surfacing a descriptive failure.
            executionCts.Dispose();
            throw new SentinelCoreExecutionException($"The core workflow did not finish within its {ExecutionTimeout.TotalMinutes:0}-minute execution budget and was cancelled.", oce);
        }
        catch (Exception ex)
        {
            // Disposal is owned by the caller of RelayRunEventsAsync; this run never produced a stream.
            executionCts.Dispose();
            throw new SentinelCoreExecutionException("Failed to execute the workflow.", ex);
        }


        await StopRunAsync(run).ConfigureAwait(false);
        executionCts.Dispose();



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
        Workflow evidenceGatheringWorkflow = await new EvidenceGatheringSubWorkflowBuilder(_agentFactory).BuildEvidenceGatheringWorkflow();
        SubWorkflowExecutor subWorkflowExecutor = new(evidenceGatheringWorkflow, Reporter, EventProcessor, _orchestrationOptions);
        SignalClassifierExecutor classifierExecutor = new(_classifierAgent, Reporter, _engine);
        DirectAnswerExecutor directAnswerAgentExec = new(_theCoreAgent, _theCoreSession, Reporter, _orchestrationOptions);
        ExecutorPlaceholder intakeOne = new("intake1");
        ExecutorPlaceholder intaketwo = new("intake2");
        ExecutorPlaceholder automationIntake = new("automationIntake");
        CaseStatusRouterExecutor caseRouter = new(_engine, null, Reporter);



        // ── Compose the switch-based routing graph ─────────────────────────────────────────
        // First stop: provenance gate (fail-closed), then the Safety gate. Rejected
        // messages yield a user-visible notice and end here — they never reach a model.
        WorkflowBuilder builder = new(executors.ProvenanceGateExecutor);
        builder.AddEdge<ChatMessage>(executors.ProvenanceGateExecutor, executors.SecurityGate, ProvenanceGatePassed); // only validated messages continue
        builder.AddEdge<ChatMessage>(executors.SecurityGate, executors.SafetyExecutor, null);
        builder.AddEdge<ChatMessage>(executors.SafetyExecutor, executors.ChatTypeRouterExecutor, null);

        builder.AddEdge<ChatMessage>(executors.ChatTypeRouterExecutor, directAnswerAgentExec, ChatTypeRouterExecutor.RoutesTo(nameof(ChatType.Chat))); // TheCore direct answer branch
        builder.AddEdge<ChatMessage>(executors.ChatTypeRouterExecutor, executors.NewCaseExecutor, ChatTypeRouterExecutor.RoutesTo(nameof(ChatType.Investigation))); // Investigation branch
        builder.AddEdge<ChatMessage>(executors.NewCaseExecutor, classifierExecutor, null);
        builder.AddEdge<ChatMessage>(classifierExecutor, subWorkflowExecutor, null);

        builder.AddEdge(subWorkflowExecutor, executors.PersistReportExecutor, null);
        builder.AddEdge(executors.PersistReportExecutor, caseRouter, null);

        // -- ------- Investigate Branch -------------------------
        // Case creation runs first so the case exists before the safety gate evaluates the signal.
        // The safety gate stamps safety metadata on the message; the status router then maps that
        // metadata to a case status via the case flow engine. Only after routing does the evidence-
        // gathering team receive the case-bound objective.

        builder.WithName("TheCoreWorkflow").WithDescription("The main investigation and case management workflow");

        // ── Register output sources ─────────────────────────────────────────────────────────
        // MAF only surfaces yielded values from executors registered via WithOutputFrom;
        // without this registration no executor output ever reaches the WorkflowOutputEvent stream.
        // Every executor step in the graph is registered. Only notices yielded by the executor 
        builder.WithOutputFrom(executors.ProvenanceGateExecutor, executors.SecurityGate, executors.ChatTypeRouterExecutor, classifierExecutor, executors.SafetyExecutor, subWorkflowExecutor, executors.PersistReportExecutor, directAnswerAgentExec);


        Workflow flow = builder.Build();

        // For debug purposes
        await VisualizeWorkflowAsync(flow, cancellationToken).ConfigureAwait(false);

        return flow;

    }








    //for StreamingAggregators 
    private ExternalResponse? CallBackMethod(WorkflowEvent evt)
    {


        EventProcessor.ProcessEvent(evt);




        return null;
    }








    [Experimental("MAAI001")]
    private async Task CreateAgentsAsync(CancellationToken token)
    {


        // ── Build main workflow agents ─────────────────────────────────────────────────────────
        // Long term context enriched with extended knowledge and memory is the Core agent's persistent session.
        _theCoreAgent = await _agentFactory.CreateAgentAsync(new AgentCreationRequest { Preset = AgentPreset.CoreAgent }, token);

        _theCoreSession = await _theCoreAgent.CreateSessionAsync(token);

        // ── Build MAG sub-workflow agents ─────────────────────────────────────────────────────
        // The presets carry each role's instructions, so the requests override only the display
        // name and description; task instructions are appended only where they add new text.
        _classifierAgent = await _agentFactory.CreateAgentAsync(new AgentCreationRequest { Preset = AgentPreset.ClassifierAgent, AgentName = "SignalClassifier", AgentDescription = "Classifies the signal and produces an investigation objective" }, token);
        _managerAgent = await _agentFactory.CreateAgentAsync(new AgentCreationRequest { Preset = AgentPreset.ManagerAgent, AgentName = "ManagerCoordinator", AgentDescription = "Coordinates the investigation team and monitors progress" }, token);
        _evidenceCollectorAgent = await _agentFactory.CreateAgentAsync(new AgentCreationRequest { Preset = AgentPreset.EvidenceCollectorRole, AgentName = "EvidenceCollector", AgentDescription = "Collects evidence for the investigation", TaskInstructions = AgentInstructionConstants.EVIDENCE_COLLECTOR }, token);
        _adversarialAgent = await _agentFactory.CreateAgentAsync(new AgentCreationRequest { Preset = AgentPreset.AdversarialAgent, AgentName = "AdversarialAnalyst", AgentDescription = "The challenger of the collected evidence", TaskInstructions = AgentInstructionConstants.ADVERSARIAL_AGENT }, token);
        _researcherAgent = await _agentFactory.CreateAgentAsync(new AgentCreationRequest { Preset = AgentPreset.WorkerAgent, AgentName = "Researcher", AgentDescription = "Conducts research related to the investigation and fact checker.", TaskInstructions = AgentInstructionConstants.TEAM_RESEARCHER }, token);
        _finalReportWriterAgent = await _agentFactory.CreateAgentAsync(new AgentCreationRequest { Preset = AgentPreset.AggregatorAgent, AgentName = "CaseReportAuthor", AgentDescription = "Aggregates the results from all workers and generates the final case report." }, token);

        //Participants must be verified and created before the sub-workflow is built.
        //The sub-workflow is built here, but it is not executed directly.
        //Instead, it is added to the parent workflow as a sub-workflow executor.
        //This allows the parent workflow to manage the execution of the sub-workflow and handle its outputs appropriately.
        Throw.IfNull(_managerAgent);
        Throw.IfNull(_evidenceCollectorAgent);
        Throw.IfNull(_adversarialAgent);
        Throw.IfNull(_researcherAgent);
        Throw.IfNull(_finalReportWriterAgent);



        Reporter.ReportInfo("Agent profiles constructed.");
        _theCoreWorkflow = await BuildWorkflow(token);
    }








    /// <summary>
    ///     Condition for the provenance edges (the entry gate and the model-boundary integrity re-check). Both
    private static bool ProvenanceGatePassed(object? output)
    {
        return output is not null;
    }








    [Temporary("Will most likely  be removed before shipping")]
    private async IAsyncEnumerable<WorkflowEvent> RelayRunEventsAsync(Run run, CancellationTokenSource executionCts, [EnumeratorCancellation] CancellationToken token)
    {
        try
        {
            // NewEvents is the framework's documented way to consume a non-streaming run: it returns every
            // event the halted run emitted, including WorkflowOutputEvent for yielded executor output.
            foreach (WorkflowEvent evt in run.NewEvents)
            {
                token.ThrowIfCancellationRequested();

                // The console trace mirrors the relay, so the parent run's full event stream — lifecycle,
                // executor, super step, and output events included — is accounted for outside the UI channel.

                yield return evt;
            }
        }
        finally
        {
            await StopRunAsync(run).ConfigureAwait(false);
            executionCts.Dispose();
        }
    }








    /// <summary>
    ///     Stops and disposes a run, cancelling it if it is still executing.
    /// </summary>
    /// <param name="run">The run to stop, or <c>null</c> when the run never started.</param>
    private async Task StopRunAsync(IAsyncDisposable? run)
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
            Reporter.ReportWarning($"The core workflow run did not stop within {RunShutdownTimeout.TotalSeconds:0} seconds of cancellation.", ex);
        }
        catch (Exception ex)
        {
            // Cleanup must not replace the cancellation the caller is already propagating.
            Reporter.ReportWarning("The core workflow run could not be stopped after cancellation.", ex);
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
}
