// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         GenerateInvestigationObjective.cs
// Author: Kyle L. Crowder
// Build Num:  112518



using SentinelCore.Contracts.Abstractions;




namespace SentinelCore.Orchestrations.Workflows.Executors;




[YieldsOutput(typeof(ChatMessage))]
public sealed partial class Terminate : Executor
{
    private readonly ISystemReporter _reporter;








    /// <summary>
    ///     Initializes a new instance of the <see cref="Terminate" /> class.
    /// </summary>
    /// <param name="reporter">The system reporter for logging.</param>
    public Terminate(ISystemReporter reporter) : base("Terminate")
    {
        _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
    }








    public string Name { get; } = "TerminateWorkflow";


    [MessageHandler]
    public ValueTask ExecutionHalt(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        _reporter.ReportInfo("Workflow terminated.");
        return ValueTask.CompletedTask;
    }



}
