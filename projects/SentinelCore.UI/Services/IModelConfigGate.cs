// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         IModelConfigGate.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using System.Net.Sockets;

using Microsoft.Extensions.Logging.Abstractions;

using SentinelCore.Contracts.Contracts;
using SentinelCore.Contracts.Mcp;
using SentinelCore.Orchestrations.Agents;
using SentinelCore.Orchestrations.Agents.AgentPresets;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Infrastructure.Providers;



namespace SentinelCore.UI.Services;



/// <summary>
///     Evaluates whether every preset has a usable model card and whether the model services the
///     platform needs are reachable. Chat features gate on this (blocking), the embedding card raises
///     system degradation (non-blocking capability loss), and both surface through banners.
/// </summary>
public interface IModelConfigGate
{



    /// <summary>
    ///     Gets a value indicating whether every SentinelCore-owned MCP server is connected.
    /// </summary>
    /// <remarks>
    ///     A disconnected own server leaves the agent toolsets incomplete, so this blocks agent execution the
    ///     same way an unreachable model service does. It is never terminal: repairing the server clears
    ///     the gate on the next evaluation. External HTTP servers are not counted: a failed or unreachable
    ///     remote server is a capability the operator can live without, so it must never freeze chat
    ///     (fail-open, like every non-trust component).
    /// </remarks>
    bool AreMcpServersHealthy
    {
        get => true;
    }

    /// <summary>
    ///     Gets a value indicating whether every preset resolver binds a card and the model service is
    ///     reachable. Chat and agent execution gate on this.
    /// </summary>
    bool IsConfigurationComplete { get; }

    /// <summary>
    ///     Gets a value indicating whether the embedding card is unusable, which degrades the platform:
    ///     vector capabilities suspend and investigation continues. Recovery is automatic when the card
    ///     becomes usable again.
    /// </summary>
    bool IsEmbeddingDegraded { get; }

    /// <summary>
    ///     Gets a value indicating whether the model service is reachable and responding.
    /// </summary>
    bool IsOllamaAvailable { get; }

    /// <summary>
    ///     Gets the display names of the SentinelCore-owned MCP servers that are not connected.
    /// </summary>
    /// <remarks>
    ///     Only locally launched (stdio) servers count as gate owners. External HTTP servers are excluded:
    ///     their failure is reported nowhere through this list and never blocks execution.
    /// </remarks>
    IReadOnlyList<string> UnhealthyMcpServers
    {
        get => [];
    }





    /// <summary>
    ///     Builds the blocking banner message: the model service failure first, then our own disconnected MCP
    ///     servers, then the presets without a card. Send stays disabled while any blocking condition holds.
    /// </summary>
    /// <returns>The message to display, or an empty string when every blocking condition is satisfied.</returns>
    string BuildGateMessage();





    /// <summary>
    ///     Builds the degradation banner message, which names the suspended vector capabilities and the
    ///     reason. An empty string when the platform is not degraded.
    /// </summary>
    /// <returns>The degradation message, or an empty string when the embedding card is usable.</returns>
    string BuildDegradationMessage();





    /// <summary>
    ///     Returns the non-blocking readiness warnings, currently the catalogue tools that do not conform
    ///     to the tool group naming scheme.
    /// </summary>
    /// <remarks>
    ///     Uncategorized tools (foreign to the naming convention) are a warning and stay reachable by explicit
    ///     name; they are excluded from every grouping, including every-tools selections. Suspect tools (they
    ///     carry the root but no registered group claims them) are unreachable: they are excluded from every
    ///     grouping and from resolution by name.
    /// </remarks>
    /// <returns>The warning messages, or an empty list when there is nothing to report.</returns>
    IReadOnlyList<string> GetReadinessWarnings() => [];
}



/// <summary>
///     Default <see cref="IModelConfigGate" /> that evaluates the preset card bindings, the embedding
///     cards health, and the services the agent toolsets need.
/// </summary>
public sealed class ModelConfigGate : IModelConfigGate
{
    private const string DefaultOllamaHost = "http://127.0.0.1:11434";

    private readonly IEmbeddingCardHealth _embeddingHealth;

    private readonly IMcpServerRegistry? _mcpServerRegistry;

    private readonly IModelResolver _modelResolver;





    /// <summary>
    ///     Creates a gate over the preset card bindings, the embedding card health, and the services.
    /// </summary>
    /// <param name="modelResolver">Resolver used to determine the card binding for each preset.</param>
    /// <param name="embeddingHealth">
    ///     The embedding card health the runtime pipeline records. Optional so the gate degrades to
    ///     card-presence checks when the runtime seam is absent.
    /// </param>
    /// <param name="mcpServerRegistry">
    ///     Optional MCP registry. When supplied, a disconnected server blocks agent execution; when absent
    ///     the gate degrades to the model-only check.
    /// </param>
    public ModelConfigGate(IModelResolver modelResolver, IEmbeddingCardHealth? embeddingHealth = null, IMcpServerRegistry? mcpServerRegistry = null)
    {
        _modelResolver = modelResolver ?? throw new ArgumentNullException(nameof(modelResolver));
        _embeddingHealth = embeddingHealth ?? new EmbeddingCardHealthMonitor(NullLogger<EmbeddingCardHealthMonitor>.Instance);
        _mcpServerRegistry = mcpServerRegistry;
    }





    /// <summary>
    ///     Gets the binding aliases the preset catalog binds through that have no model card. A preset
    ///     without a card is a blocking gate condition, not a fallback: the operator configures it on the
    ///     Model Configuration page.
    /// </summary>
    public IReadOnlyList<string> UnconfiguredAgents
    {
        get
        {
            List<string> missing = [];

            foreach (AgentPreset preset in Enum.GetValues<AgentPreset>())
            {
                AgentPresetDefinition definition = AgentPresetDefinition.FromName(preset);

                if (_modelResolver.ResolveByPreset(definition) is null)
                {
                    missing.Add(definition.ModelCardAlias ?? definition.AgentName);
                }
            }

            return missing;
        }
    }





    /// <summary>
    ///     Gets a value indicating whether every registered MCP server is connected.
    /// </summary>
    public bool AreMcpServersHealthy
    {
        get => UnhealthyMcpServers.Count == 0;
    }





    /// <summary>
    ///     Builds the blocking banner message: the model service failure first, then the disconnected MCP
    ///     servers, then the presets without a card.
    /// </summary>
    /// <returns>The message to display, or an empty string when every blocking condition is satisfied.</returns>
    public string BuildGateMessage()
    {
        if (!IsOllamaAvailable)
        {
            return "The model service is not available. Please ensure it is running and accessible at the configured endpoint.";
        }

        IReadOnlyList<string> unhealthy = UnhealthyMcpServers;

        if (unhealthy.Count > 0)
        {
            return "These MCP servers are not connected, so the agent toolsets are incomplete: " + $"{string.Join(", ", unhealthy)}. Start or repair them and retry; no agent action can run until they are reachable.";
        }

        IReadOnlyList<string> missing = UnconfiguredAgents;

        if (missing.Count == 0)
        {
            return string.Empty;
        }

        return "Model configuration is incomplete. Open the Model Configuration page and set a " + $"provider, model, and endpoint for: {string.Join(", ", missing)}.";
    }





    /// <summary>
    ///     Builds the degradation banner message, naming the suspended vector capabilities and the reason.
    /// </summary>
    /// <returns>The degradation message, or an empty string when the embedding card is usable.</returns>
    public string BuildDegradationMessage()
    {
        if (!IsEmbeddingDegraded)
        {
            return string.Empty;
        }

        string reason = _embeddingHealth.Problem ?? "No embedding card is configured.";

        return "System degraded - vector capabilities are suspended: the signal duplicate net, pattern memory, knowledge retrieval, and context enrichment. " + $"Exact-text suppression and investigation continue. {reason}";
    }





    /// <summary>
    ///     Gets a value indicating whether agent execution may proceed: the model service is reachable,
    ///     every MCP server is connected, and every preset binds a card.
    /// </summary>
    public bool IsConfigurationComplete
    {
        get => IsOllamaAvailable && AreMcpServersHealthy && UnconfiguredAgents.Count == 0;
    }





    /// <summary>
    ///     Gets a value indicating whether the embedding card is absent, unbuildable, or reported unhealthy.
    /// </summary>
    public bool IsEmbeddingDegraded
    {
        get => _modelResolver.ResolveEmbeddingCard() is null || _embeddingHealth.Problem is not null;
    }





    /// <summary>
    ///     Gets a value indicating whether the model service accepts a TCP connection on the configured host.
    /// </summary>
    public bool IsOllamaAvailable
    {
        get
        {
            try
            {
                string ollamaHost = Environment.GetEnvironmentVariable("OLLAMA_HOST", EnvironmentVariableTarget.User) ?? DefaultOllamaHost;
                Uri ollamaUri = new(ollamaHost);
                using TcpClient client = new();
                IAsyncResult result = client.BeginConnect(ollamaUri.Host, ollamaUri.Port, null, null);
                bool success = result.AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(2));
                return success;
            }
            catch
            {
                return false;
            }
        }
    }





    /// <summary>
    ///     Gets the display names of the SentinelCore-owned MCP servers that are not connected.
    /// </summary>
    /// <remarks>
    ///     Only locally launched (stdio) servers gate execution: SentinelCore spawns them, so their loss
    ///     empties the toolsets. External HTTP servers are fail-open and are never listed here, so an
    ///     unreachable third-party endpoint cannot hold the gate.
    /// </remarks>
    public IReadOnlyList<string> UnhealthyMcpServers
    {
        get
        {
            if (_mcpServerRegistry is null)
            {
                return [];
            }

            return
            [
                    .. _mcpServerRegistry.GetServersSnapshot()
                                         .Where(server => server.Definition.TransportType is McpServerTransportType.Stdio)
                                         .Where(server => server.Status is not McpServerStatus.Connected)
                                         .Select(server => server.Definition.DisplayName)
            ];
        }
    }





    /// <summary>
    ///     Returns the non-blocking readiness warnings: the catalogue tools that do not conform to the
    ///     tool group naming scheme.
    /// </summary>
    /// <returns>The warning messages, or an empty list when there is nothing to report.</returns>
    public IReadOnlyList<string> GetReadinessWarnings()
    {
        if (_mcpServerRegistry is null)
        {
            return [];
        }

        List<string> toolNames = [.. _mcpServerRegistry.GetToolsFromCache().Select(tool => tool.Name)];
        IReadOnlyList<string> uncategorized = AgentToolGroupCatalog.Uncategorized(toolNames);
        IReadOnlyList<string> suspect = AgentToolGroupCatalog.Suspect(toolNames);

        if (uncategorized.Count == 0 && suspect.Count == 0)
        {
            return [];
        }

        List<string> warnings = [];

        if (uncategorized.Count > 0)
        {
            warnings.Add($"{uncategorized.Count} MCP tool(s) are uncategorized because they do not start with a registered sc_<group>_ prefix. They are excluded from every grouping and can only be reached by explicit name: {string.Join(", ", uncategorized)}.");
        }

        if (suspect.Count > 0)
        {
            warnings.Add($"{suspect.Count} MCP tool(s) are suspect because they carry the sc_ root but no registered tool group claims them. They may be misnamed on the MCP server or malicious, and they are unreachable: excluded from every grouping and from resolution by name: {string.Join(", ", suspect)}.");
        }

        return warnings;
    }
}
