// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         CaseUpdateExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.CaseFlowEngine.Lifecycle;
using SentinelCore.Contracts.Abstractions;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Executor that updates a case in the case flow engine.
///     Stub — not yet implemented.
/// </summary>
[YieldsOutput(typeof(string))]
public sealed partial class CaseUpdateExecutor : SentinelExecutorBase
{



    /// <summary>
    ///     Initializes a new instance of the <see cref="CaseUpdateExecutor" /> class.
    /// </summary>
    /// <param name="engine">The case flow engine for case lifecycle operations; reserved for the pending implementation.</param>
    /// <param name="reporter">The system reporter for logging and event publishing.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="reporter" /> is <see langword="null" />.</exception>
    public CaseUpdateExecutor(ICaseFlowEngine engine, ISystemReporter reporter) : base("CaseUpdateExec", reporter)
    {
        // The engine is reserved for the pending case-update implementation; nothing
        // consumes it in the stub handler today.
    }








    /// <summary>
    ///     Handles case update operations.
    /// </summary>
    /// <param name="message">The input message to process.</param>
    /// <param name="context">The workflow context for shared-state updates and output yielding.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The result of processing.</returns>
    [MessageHandler]
    public ValueTask<string> HandleStringAsync(string? message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        return this.RunAsync<string, string>(message, context, static (_, _) => throw new NotImplementedException("TODO: Implement case update logic."), static reason => $"⚠️ Case update is unavailable ({reason}).", cancellationToken);
    }
}