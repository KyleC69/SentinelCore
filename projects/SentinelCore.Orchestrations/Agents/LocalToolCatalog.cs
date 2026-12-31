// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         LocalToolCatalog.cs
// Author: Kyle L. Crowder
// Build Num:  121307



using SentinelCore.Orchestrations.Abstractions;


namespace SentinelCore.Orchestrations.Agents;







/// <summary>
///     The <see cref="ILocalToolCatalog" /> backed by the <see cref="AITool" /> services registered
///     in dependency injection, materialized on first use so the agent factory is constructible
///     before the tools it enables exist.
/// </summary>
internal sealed class LocalToolCatalog(Func<IEnumerable<AITool>> source) : ILocalToolCatalog
{
    private readonly Lazy<IReadOnlyList<AITool>> _tools = new(() => [.. source()], LazyThreadSafetyMode.ExecutionAndPublication);





    /// <summary>
    ///     Returns the invocable <see cref="AITool" /> services registered in dependency injection,
    ///     materialized once on first use and served from cache afterwards, in registration order.
    /// </summary>
    /// <returns>The local tools in registration order. Never <c>null</c>.</returns>
    public IReadOnlyList<AITool> GetLocalTools()
    {
        return _tools.Value;
    }
}
