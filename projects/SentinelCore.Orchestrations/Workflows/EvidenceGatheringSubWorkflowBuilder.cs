// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         EvidenceGatheringSubWorkflowBuilder.cs
// Author: Kyle L. Crowder
// Build Num:  121620



#pragma warning disable MAAI001
using MSPromptOverrides = Microsoft.Agents.AI.Workflows.MagenticPromptOverrides;
#pragma warning restore MAAI001
using System.Diagnostics.CodeAnalysis;

using SentinelCore.CaseFlowEngine.Infrastructure;
using SentinelCore.Orchestrations.Orchestrations;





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



    private readonly AIAgent _adversarialAgent;
    private readonly AIAgent _evidenceCollectorAgent;
    private readonly AIAgent _finalReportWriterAgent;
    private readonly AIAgent _managerAgent;
    private readonly AIAgent _researcherAgent;





    /// <summary>
    ///     Initializes a new instance of the <see cref="EvidenceGatheringSubWorkflowBuilder" /> class with the
    ///     investigation team's participants, which must already exist.
    /// </summary>
    /// <param name="managerAgent">The Magentic orchestrator that coordinates the team.</param>
    /// <param name="evidenceCollectorAgent">The agent that collects evidence for the investigation.</param>
    /// <param name="adversarialAgent">The agent that challenges the collected evidence.</param>
    /// <param name="researcherAgent">The agent that researches and fact-checks the investigation.</param>
    /// <param name="finalReportWriterAgent">The agent that aggregates the team's results into the final case report.</param>
    /// <exception cref="ArgumentNullException">Thrown when any participant is <c>null</c>.</exception>
    public EvidenceGatheringSubWorkflowBuilder(AIAgent managerAgent, AIAgent evidenceCollectorAgent, AIAgent adversarialAgent, AIAgent researcherAgent, AIAgent finalReportWriterAgent)
    {
        // Fail fast with named errors instead of passing nullable participants into the team.
        Throw.IfNull(managerAgent);
        Throw.IfNull(evidenceCollectorAgent);
        Throw.IfNull(adversarialAgent);
        Throw.IfNull(researcherAgent);
        Throw.IfNull(finalReportWriterAgent);


        _managerAgent = managerAgent;
        _evidenceCollectorAgent = evidenceCollectorAgent;
        _adversarialAgent = adversarialAgent;
        _researcherAgent = researcherAgent;
        _finalReportWriterAgent = finalReportWriterAgent;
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
    public Workflow BuildEvidenceGatheringWorkflow()
    {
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
        // No output designation is applied: designating a participant replaces the orchestration's default
        // output sources, and the orchestrator is the executor that yields the team's final answer as a
        // List<ChatMessage>. With a designation present the orchestrator is not an output source, so its
        // terminal payload is dropped silently and the run completes with no report at all.
        Workflow workflow = new MagenticWorkflowBuilder(_managerAgent).AddParticipants(_evidenceCollectorAgent, _adversarialAgent, _researcherAgent, _finalReportWriterAgent) // Added reporting agent back in
                .WithName("ForensicsInvestigationTeamWorkflow")
                .WithDescription("A powerful manager coordinates the investigation team and monitors the activities and progress of the evidence collector, adversarial analyst, and researcher.")
                .RequirePlanSignoff(false)
                .WithPromptOverrides(over)
                .WithMaxRounds(15)
                .WithMaxResets(3)
                .WithMaxStalls(2)
                .Build();





        return workflow;
    }
}
