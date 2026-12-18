// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ISentinelAgentFactory.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using SentinelCore.Orchestrations.Agents.AgentPresets;




namespace SentinelCore.Orchestrations.Abstractions;





/// <summary>
///     Creates Sentinel Core agents from reusable presets, binding toolsets from the live tool catalogue at
///     construction time.
/// </summary>
/// <remarks>
///     <para>
///         Every agent must be constructed through this factory. <c>ChatClientAgent</c> is never constructed
///         directly by call sites.
///     </para>
///     <para>
///         A preset declares the default tool groups for the agent role it represents. An
///         <see cref="AgentToolSelection" /> supplied at the call site is an override: it replaces the preset's
///         groups rather than unioning with them, so a call site can reduce an agent's toolset.
///     </para>
/// </remarks>
public interface ISentinelAgentFactory
{
    /// <summary>
    ///     Creates an agent from the construction request: the preset supplies the role, instructions
    ///     and default tool groups, and the request's optional members override the details the call
    ///     site controls (name, description, task instructions, tool selection, response format).
    /// </summary>
    /// <param name="request">The construction request describing the preset and the call-site overrides.</param>
    /// <param name="cancellationToken">A token to cancel the construction.</param>
    /// <returns>The constructed agent.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the preset has no usable model card, which is a blocking gate condition, or
    ///     when a tool selection names an unregistered tool group.
    /// </exception>
    Task<AIAgent> CreateAgentAsync(AgentCreationRequest request, CancellationToken cancellationToken = default);








    /// <summary>
    ///     Refreshes the tool cache by querying the MCP server registry for the latest tools.
    ///     This should be called when the MCP server registry changes (e.g., after servers are started).
    /// </summary>
    void RefreshToolCache();
}
