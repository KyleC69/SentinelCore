// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         InvestigationWorkflow.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using System.Diagnostics.CodeAnalysis;

using Microsoft.Extensions.Options;

using SentinelCore.CaseFlowEngine.Contracts;
using SentinelCore.CaseFlowEngine.Lifecycle;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Agents;
using SentinelCore.Orchestrations.Agents.AgentPresets;
using SentinelCore.Orchestrations.Infrastructure.DependencyInjection;
using SentinelCore.Orchestrations.Services;
using SentinelCore.Orchestrations.Workflows.Executors;




namespace SentinelCore.Orchestrations.Workflows;




/// <summary>
/// This class is used to encapsulate a workflow and it's dependencies
///     There is a public BuildWorkflow() method that will build the workflow and return it to the caller.
///     It can then be run by itself or become a step in a larger workflow. The workflow is built using the WorkflowBuilder class and the steps are added to it in the order they should be executed.
/// </summary>
public class InvestigationWorkflow : WorkflowBase
{
    private readonly ISystemReporter _reporter;
    private readonly ICaseFlowEngine _cfe;
    private AIAgent agent;
    private readonly ISentinelAgentFactory _factory;
    private readonly IOptionsMonitor<OrchestrationOptions> _orchestrationOptions;
    private readonly IExecutorFactory _executorFactory;
    private readonly ICaseDataGateway _caseData;








    public InvestigationWorkflow(ISystemReporter reporter, IWorkflowEventProcessor eventProcessor,ICaseDataGateway caseDataGateway, ISentinelAgentFactory sentinelAgentFactory, IOptionsMonitor<OrchestrationOptions> orchestrationOptions, ICaseFlowEngine caseEngine, IExecutorFactory executorFactory) : base(reporter, eventProcessor, orchestrationOptions.CurrentValue)
    {

        _caseData =caseDataGateway;
        _reporter = reporter;
        _cfe = caseEngine;
        _factory = sentinelAgentFactory;
        _orchestrationOptions = orchestrationOptions;
        _executorFactory = executorFactory;
    }








    public string Description { get; } = "Forensic Investigation Team Workflow";
    public string Name { get; } = "ForensicInvestigationTeam";








    [Experimental("MAAI001")]
    public async Task<Workflow> BuildWorkflowAsync()
    {
        agent = await _factory.CreateAgentAsync(new AgentCreationRequest { Preset = AgentPreset.ClassifierAgent });
        AIAgent caseReportWriter = await _factory.CreateAgentAsync(new AgentCreationRequest { Preset = AgentPreset.AggregatorAgent, AgentName = "CaseReportAuthor", AgentDescription = "Aggregates the results from all workers and generates the final case report." });
        AIAgent reviewerAIAgent = await _factory.CreateAgentAsync(new AgentCreationRequest { Preset = AgentPreset.UtilityAgent, AgentName = "ReviewerAgent", AgentDescription = "Reviews the case report for accuracy and completeness." });

        CaseIntakeExecutor intakeExecutor = new();
        SignalClassifierExecutor classifierExecutor = new SignalClassifierExecutor(agent, _reporter, _cfe);
        ExecutorCollection executors = _executorFactory.CreateAllExecutors();
        ReportWriterExec writerExec = new ReportWriterExec(caseReportWriter, _reporter, _orchestrationOptions);
        PersistReport persistReportExec = new PersistReport(_reporter,_caseData);
        

        // -------  SUB-WORKFLOW  MAGENTIC GROUP----------------
        EvidenceGatheringSubWorkflowBuilder evidenceTeam = new EvidenceGatheringSubWorkflowBuilder(_factory);
        Workflow subWorkflow = await evidenceTeam.BuildEvidenceGatheringWorkflow().ConfigureAwait(false);
        ExecutorBinding subbinder = subWorkflow.BindAsExecutor("InvestigationSubWorkflow");
        QualityControl qcExec = new QualityControl(reviewerAIAgent, _cfe);








        WorkflowBuilder builder = new(intakeExecutor);
                builder.AddEdge(intakeExecutor, classifierExecutor);         // Classifier
        builder.AddEdge(classifierExecutor, subbinder);                     // Subworkflow Magentic Group
        builder.AddEdge(subbinder, writerExec);                             // /report writer.
        builder.AddEdge(writerExec, persistReportExec);       // Persist Report
        builder.AddEdge(persistReportExec,qcExec); // Quality Control
        builder.AddEdge(qcExec,null);
        return builder.Build();
    }
















}
