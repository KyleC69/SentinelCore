// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         IExecutorFactory.cs
// Author: Kyle L. Crowder
// Build Num:  120221



namespace SentinelCore.Orchestrations.Abstractions;





using SentinelCore.Orchestrations.Infrastructure.DependencyInjection;





/// <summary>
///     Creates the executor set used by the TheCore workflow graph, so orchestration classes depend on
///     this port instead of resolving executors through <see cref="IServiceProvider" />
///     (dependency inversion at the composition root).
/// </summary>
/// <remarks>
///     Port declared in <c>Abstractions/</c> per the repository's one-interface-per-file pattern
///     (<see cref="ISentinelAgentFactory" />, <see cref="IChatClientFactory" />). The implementation
///     (<c>ExecutorFactory</c>) constructs executors via <c>ActivatorUtilities</c>; consumers receive the
///     instance through constructor injection.
/// </remarks>
public interface IExecutorFactory
{
    /// <summary>
    ///     Creates all non-agent executors required by the TheCore graph in a single call.
    /// </summary>
    /// <returns>The executor collection wired into <see cref="Microsoft.Agents.AI.Workflows.WorkflowBuilder" />.</returns>
    ExecutorCollection CreateAllExecutors();
}
