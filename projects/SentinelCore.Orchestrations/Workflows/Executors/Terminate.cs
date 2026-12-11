// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         Terminate.cs
// Author: Kyle L. Crowder
// Build Num:  121010



using SentinelCore.Contracts.Abstractions;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Terminal sink of The Core graph: logs the end of the run and dispatches nothing further.
/// </summary>
/// <param name="reporter">The system reporter for logging.</param>
[YieldsOutput(typeof(ChatMessage))]
public sealed partial class Terminate(ISystemReporter reporter) : Executor<ChatMessage>("Terminate")
{
    private readonly ISystemReporter _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));








    /// <summary>
    ///     Gets the display name recorded for the terminal step.
    /// </summary>
    public string Name { get; } = "TerminateWorkflow";








    /// <summary>
    ///     Handles the final message of a run by reporting termination and dispatching nothing.
    /// </summary>
    /// <param name="message">The message arriving at the terminal step.</param>
    /// <param name="context">The workflow context for the terminal step.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A completed task.</returns>
    public override ValueTask HandleAsync(ChatMessage message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        _reporter.ReportInfo("Workflow terminated.");
        return ValueTask.CompletedTask;
    }
}
