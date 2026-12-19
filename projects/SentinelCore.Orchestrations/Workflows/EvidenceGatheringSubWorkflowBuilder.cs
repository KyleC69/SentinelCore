// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         EvidenceGatheringSubWorkflowBuilder.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using System.Diagnostics.CodeAnalysis;

using SentinelCore.CaseFlowEngine.Infrastructure;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Agents.AgentPresets;
using SentinelCore.Orchestrations.Agents;
using SentinelCore.Orchestrations.Orchestrations;

#pragma warning disable MAAI001
using MSPromptOverrides = Microsoft.Agents.AI.Workflows.MagenticPromptOverrides;
#pragma warning restore MAAI001




namespace SentinelCore.Orchestrations.Workflows;





/// <summary>
///     Builds the Magentic evidence-gathering sub-workflow: the forensics investigation team whose manager
///     coordinates the evidence collector, the adversarial analyst, the researcher, and the case report author
///     to assemble the evidence that supports an investigation objective.
/// </summary>
/// <remarks>
///     The team's participants are not created here: the orchestration's agent factory creates each member once,
///     the parent graph shares the same instances, and this builder only assembles them into the bounded team.
///     Call <see cref="BuildEvidenceGatheringWorkflow" /> once the participants exist; it returns the fully
///     built, run-ready sub-workflow.
/// </remarks>
public sealed class EvidenceGatheringSubWorkflowBuilder
{



    private  AIAgent? _adversarialAgent;
    private  AIAgent? _evidenceCollectorAgent;
    private  AIAgent? _finalReportWriterAgent;
    private  AIAgent? _managerAgent;
    private  AIAgent? _researcherAgent;
    private readonly ISentinelAgentFactory _agentFactory;








    /// <summary>
    ///     Initializes a new instance of the <see cref="EvidenceGatheringSubWorkflowBuilder" /> class.
    /// </summary>
    /// <param name="agentFactory">The agent factory that builds the team's participants in <see cref="CreateAgentsAsync" />.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="agentFactory" /> is <c>null</c>.</exception>
    public EvidenceGatheringSubWorkflowBuilder(ISentinelAgentFactory agentFactory)
    {
        _agentFactory = agentFactory ?? throw new ArgumentNullException(nameof(agentFactory));
    }

    internal async Task CreateAgentsAsync()
    {
        _managerAgent = await _agentFactory.CreateAgentAsync(new AgentCreationRequest { Preset = AgentPreset.ManagerAgent, AgentName = "ManagerCoordinator", AgentDescription = "Coordinates the investigation team and monitors progress" });
        _evidenceCollectorAgent = await _agentFactory.CreateAgentAsync(new AgentCreationRequest { Preset = AgentPreset.EvidenceCollectorRole, AgentName = "EvidenceCollector", AgentDescription = "Collects evidence for the investigation", TaskInstructions = AgentInstructionConstants.EVIDENCE_COLLECTOR });
        _adversarialAgent = await _agentFactory.CreateAgentAsync(new AgentCreationRequest { Preset = AgentPreset.AdversarialAgent, AgentName = "AdversarialAnalyst", AgentDescription = "The challenger of the collected evidence", TaskInstructions = AgentInstructionConstants.ADVERSARIAL_AGENT });
        _researcherAgent = await _agentFactory.CreateAgentAsync(new AgentCreationRequest { Preset = AgentPreset.WorkerAgent, AgentName = "Researcher", AgentDescription = "Conducts research related to the investigation and fact checker.", TaskInstructions = AgentInstructionConstants.TEAM_RESEARCHER });

    }






    /// <summary>
    ///     Constructs and configures the evidence gathering sub-workflow for the Multi-Agent Group (MAG).
    /// </summary>
    /// <remarks>
    ///     The resulting workflow is tailored for evidence collection to support the parent orchestration's
    ///     investigation hypothesis.
    /// </remarks>
    /// <returns>
    ///     A fully built <see cref="Workflow" /> instance representing the evidence gathering sub-workflow.
    /// </returns>
    [Experimental("MAAI001")]
    public async Task<Workflow> BuildEvidenceGatheringWorkflow()
    {
        await CreateAgentsAsync();
        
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
        Throw.IfNull(_managerAgent,nameof(_managerAgent));
        Throw.IfNull(_evidenceCollectorAgent,nameof(_evidenceCollectorAgent));
        Throw.IfNull(_adversarialAgent,nameof(_adversarialAgent));
        Throw.IfNull(_researcherAgent,nameof(_researcherAgent));
        
        //-------------------  Magentic Group workflow  -------------------
        // No output designation is applied (verified against Microsoft.Agents.AI.Workflows 1.29.0 IL):
        // - WithOutputFrom and WithIntermediateOutputFrom share one memoized designation map on
        //   OrchestrationBuilderBase; ApplyOutputDesignations skips applyDefaults whenever the map is
        //   non-null, so ANY explicit designation (intermediate included) suppresses BOTH Magentic
        //   defaults. The orchestrator is then no longer an output source, its final List<ChatMessage>
        //   yield is never emitted, and the run completes with no report at all.
        // - The short-circuit is permanent: designations resolve through the participant map only, and
        //   the manager/orchestrator binding is not addressable, so re-designating it throws
        //   "not a participant in this Magentic workflow".

        Workflow workflow = new MagenticWorkflowBuilder(_managerAgent)
                .AddParticipants([_evidenceCollectorAgent, _adversarialAgent, _researcherAgent])
                .WithName("ForensicsInvestigationTeamWorkflow")
                .WithDescription(
                        "A powerful manager coordinates the investigation team and monitors the activities and progress of the evidence collector, adversarial analyst, and researcher.")
                .RequirePlanSignoff(false)
                .WithPromptOverrides(over)
                .WithMaxRounds(15)
                .WithMaxResets(3)
                .WithMaxStalls(2)
                .Build();





        return workflow;
    }
}
