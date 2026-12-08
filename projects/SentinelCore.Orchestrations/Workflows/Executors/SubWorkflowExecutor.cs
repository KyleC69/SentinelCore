// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         SubWorkflowExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using Newtonsoft.Json;

using SentinelCore.Contracts.Abstractions;
using SentinelCore.Orchestrations.Contracts;
using SentinelCore.Orchestrations.Services;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
/// Executes the evidence-gathering sub-workflow to completion and egresses the team's final report.
///     The sub-run's terminal output - the Magentic orchestrator's final answer, yielded exactly once
///     as a <see cref="List{ChatMessage}" /> - becomes this executor's yielded output; the parent
///     workflow surfaces it through WorkflowEventProcessor under the group-report header.
/// </summary>
/// <remarks>
/// <para>
/// The executor processes the typed <see cref="InvestigationObjective" /> provided by the classifier,
/// rendering it into the sub-run's task message. MAF ensures that messages are delivered only to
/// executors declaring the appropriate type, so this handler is the team's single entry point.
/// </para>
/// <para>
/// The sub-workflow is executed once: the objective is queued, the turn token initiates the team, and the
/// stream is monitored until completion. Only the terminal report and the error/warning event types are
/// monitored; participant updates are intermediate-tagged progress the manager already sees, not
/// operator-visible artifacts.
/// This executor does not respond to requests: no catalog function requires approval, and an
/// unexecuted tool call is treated as a fact about the team's turn rather than a decision for the host.
/// </para>
/// </remarks>
[YieldsOutput(typeof(ChatMessage))]
[YieldsOutput(typeof(List<ChatMessage>))]
[YieldsOutput(typeof(InvestigationObjective))]
public sealed partial class SubWorkflowExecutor : Executor
{
    private readonly Workflow _evidence;
    private readonly IWorkflowEventProcessor _eventProcessor;
    private readonly ISystemReporter _reporter;








    /// <summary>
    ///     Initializes a new instance of the <see cref="SubWorkflowExecutor" /> class.
    /// </summary>
    /// <param name="evidenceGather">The evidence-gathering workflow to execute; must not be null.</param>
    /// <param name="reporter">The system reporter for streaming sub-workflow diagnostics.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="evidenceGather" /> is <see langword="null" />.</exception>
    public SubWorkflowExecutor(Workflow? evidenceGather, ISystemReporter reporter, IWorkflowEventProcessor eventProcessor) : base("SubWorkflowExecutor")
    {

        _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
        _evidence = evidenceGather ?? throw new ArgumentNullException(nameof(evidenceGather));
        _eventProcessor = eventProcessor ?? throw new ArgumentNullException(nameof(eventProcessor));

    }








    /// <summary>
    /// Handles the investigation objective by executing the evidence-gathering sub-workflow.
    /// </summary>
    /// <param name="objective">The investigation objective to be processed.</param>
    /// <param name="context">The workflow context used for yielding output during execution.</param>
    /// <param name="cancellationToken">A token to observe for cancellation requests.</param>
    /// <returns>A <see cref="ValueTask"/> representing the asynchronous operation.</returns>
    /// <remarks>
    /// This method processes a typed <see cref="InvestigationObjective"/> provided by the classifier. 
    /// It initiates a sub-workflow run, where the objective is rendered into the first message of the sub-run. 
    /// The watch loop captures the untagged terminal output - the manager's final answer - and monitors
    /// the error/warning event types; when the run completes, the captured report is yielded to the parent.
    /// </remarks>
    [MessageHandler]
    public async ValueTask HandleInvestigationObjectiveAsync(InvestigationObjective? objective, IWorkflowContext context, CancellationToken cancellationToken)
    {
        _reporter.ReportInfo("Handling investigation objective. Starting Sub-workflow");
        ChatMessage inbound = new ChatMessage(ChatRole.User, JsonConvert.SerializeObject(objective));


        var obj = objective;



        await using StreamingRun run = await InProcessExecution.RunStreamingAsync(_evidence, inbound, cancellationToken: cancellationToken).ConfigureAwait(false);
        await run.TrySendMessageAsync(new TurnToken(true)).AsTask().WaitAsync(cancellationToken).ConfigureAwait(false);


        // The Magentic orchestrator yields the team's final answer exactly once, at termination, as an
        // untagged terminal output. Participant turns are intermediate-tagged AgentResponseUpdate
        // chunks - progress the manager already sees - so only the terminal report and the
        // error/warning event types are monitored here.
        List<ChatMessage>? finalReport = null;


        await foreach (WorkflowEvent evt in run.WatchStreamAsync(false, cancellationToken))
        {
            switch (evt)
            {
                case WorkflowOutputEvent output when !output.HasTag(OutputTag.Intermediate) && output.Is<List<ChatMessage>>():
                    finalReport = output.As<List<ChatMessage>>();
                    break;

                case WorkflowErrorEvent or ExecutorFailedEvent or WorkflowWarningEvent or SubworkflowErrorEvent or SubworkflowWarningEvent:
                    // Error/warning events are the only other monitored surface; the processor routes
                    // them to the reporter at the appropriate severity.
                    _eventProcessor.ProcessEvent(evt);
                    break;
            }
        }

        if (finalReport is not null)
        {
            obj.CaseReport = finalReport.ToString();
            // Egress: the parent's WithOutputFrom surfaces this list through WorkflowEventProcessor,
            // which renders it under the group-report header.
            await context.SendMessageAsync(obj, cancellationToken).AsTask().WaitAsync(cancellationToken).ConfigureAwait(false);
        }


    }
}
