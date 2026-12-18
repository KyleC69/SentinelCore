// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         InvestigationWorkflow.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using System.Diagnostics.CodeAnalysis;

using Microsoft.Extensions.Options;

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








    public InvestigationWorkflow(ISystemReporter reporter, IWorkflowEventProcessor eventProcessor, ISentinelAgentFactory sentinelAgentFactory, IOptionsMonitor<OrchestrationOptions> orchestrationOptions, ICaseFlowEngine caseEngine, IExecutorFactory executorFactory) : base(reporter, eventProcessor, orchestrationOptions.CurrentValue)
    {
        _reporter = reporter;
        _cfe = caseEngine;
        _factory = sentinelAgentFactory;
        _orchestrationOptions = orchestrationOptions;
        _executorFactory = executorFactory;
    }








    public string Description { get; }
    public string Name { get; }








    [Experimental("MAAI001")]
    public async Task<Workflow> BuildWorkflowAsync()
    {
        agent = await _factory.CreateAgentAsync(new AgentCreationRequest { Preset = AgentPreset.ClassifierAgent });
        AIAgent caseReportWriter = await _factory.CreateAgentAsync(new AgentCreationRequest { Preset = AgentPreset.AggregatorAgent, AgentName = "CaseReportAuthor", AgentDescription = "Aggregates the results from all workers and generates the final case report." });

        CaseIntakeExecutor intakeExecutor = new();
        SignalClassifierExecutor classifierExecutor = new SignalClassifierExecutor(agent, _reporter, _cfe);
        var evidenceTeam = new EvidenceGatheringSubWorkflowBuilder(_factory);
        ExecutorCollection executors = _executorFactory.CreateAllExecutors();
        Workflow subWorkflow = await evidenceTeam.BuildEvidenceGatheringWorkflow().ConfigureAwait(false);
        ExecutorBinding subbinder = subWorkflow.BindAsExecutor("InvestigationSubWorkflow");
        ReportWriterExecutor writerExec = new ReportWriterExecutor(caseReportWriter, _reporter, _orchestrationOptions);





        WorkflowBuilder builder = new(intakeExecutor);
                builder.AddEdge(intakeExecutor, classifierExecutor);
        builder.AddEdge(classifierExecutor, subbinder);
        builder.AddEdge(subbinder, writerExec);
        builder.AddEdge(writerExec, executors.PersistReportExecutor);

        return builder.Build();
    }
















}
