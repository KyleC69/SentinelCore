// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ILocalToolCatalog.cs
// Author: Kyle L. Crowder
// Build Num:  121307





namespace SentinelCore.Orchestrations.Abstractions;






/// <summary>
///     The in-process agent tools registered in dependency injection that an agent factory can bind
///     alongside MCP-server tools.
/// </summary>
/// <remarks>
///     <para>
///         The catalog resolves its tools from the container on first use rather than at factory
///         construction: the spawn-agent tool is itself one of these tools and it consumes the
///         agent factory, so a factory that materialized its tools during construction could never
///         resolve. The composition root wires the deferral; consumers see an ordinary catalog.
///     </para>
///     <para>
///         Every tool the catalog surfaces derives from <see cref="AIFunction" />: only invocable
///         tools are registered, because plain <see cref="AITool" /> metadata stubs cannot be
///         invoked by an agent.
///     </para>
/// </remarks>
public interface ILocalToolCatalog
{
    /// <summary>
    ///     Gets the registered invocable local tools. The list is materialized once and returned
    ///     from cache, so repeated resolution is cheap and stable.
    /// </summary>
    /// <returns>The local tools in registration order. Never <c>null</c>.</returns>
    IReadOnlyList<AITool> GetLocalTools();
}
