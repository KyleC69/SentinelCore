// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         LocalToolCatalog.cs
// Author: Kyle L. Crowder
// Build Num:  121307





namespace SentinelCore.Orchestrations.Agents;

using SentinelCore.Orchestrations.Abstractions;






/// <summary>
///     The <see cref="ILocalToolCatalog" /> backed by the <see cref="AITool" /> services registered
///     in dependency injection, materialized on first use so the agent factory is constructible
///     before the tools it enables exist.
/// </summary>
internal sealed class LocalToolCatalog(Func<IEnumerable<AITool>> source) : ILocalToolCatalog
{
    private readonly Lazy<IReadOnlyList<AITool>> _tools = new(() => [.. source()], LazyThreadSafetyMode.ExecutionAndPublication);





    /// <inheritdoc />
    public IReadOnlyList<AITool> GetLocalTools()
    {
        return _tools.Value;
    }
}
