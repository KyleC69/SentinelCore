// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         SentinelAgentFactory.cs
// Author: Kyle L. Crowder
// Build Num:  121307



using System.Diagnostics.CodeAnalysis;

using Microsoft.Extensions.Logging;

using Microsoft.Extensions.Options;

using SentinelCore.CaseFlowEngine.Infrastructure;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Contracts.Mcp;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Agents.AgentPresets;




// experimental API: suppressed with MAAI001




namespace SentinelCore.Orchestrations.Agents;





/// <summary>
///     Provides functionality to create and configure instances of <see cref="AIAgent" />
///     based on the provided <see cref="AgentProfile" /> or preset name.
///     <para>
///         This factory is the canonical composition boundary for the chat client, tools, and
///         agent options. It applies optional chat-client logging and OpenTelemetry instrumentation
///         according to the Diagnostics section of the runtime settings document
///         (<see cref="DiagnosticsOptions" />), read when each agent is built, and composes tools,
///         instructions and response format from the agent preset and the call site's request.
///     </para>
///     <para>
///         Instructions are composed at construction from the preset (default system + role instructions) plus
///         optional task instructions supplied by the call site; response format is enforced only when a call
///         site supplies one, otherwise the model default applies.
///     </para>
/// </summary>
public sealed class SentinelAgentFactory : ISentinelAgentFactory
{

    private volatile IReadOnlyList<AITool> _builtToolCache;
    private readonly IChatClientFactory _chatClientFactory;
    private readonly IOptionsMonitor<DiagnosticsOptions> _diagnosticsMonitor;
    private readonly ILocalToolCatalog _localToolCatalog;
    private readonly ILogger<SentinelAgentFactory> _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly IModelResolver _modelResolver;
    private readonly IMcpServerRegistry _registry;











    /// <summary>
    ///     Initializes a new instance of the <see cref="SentinelAgentFactory" /> class.
    /// </summary>
    /// <param name="chatClientFactory">Factory for creating chat clients from model profiles.</param>
    /// <param name="modelResolver">Resolves the model profile for a preset's model tier.</param>
    /// <param name="loggerFactory">The logger factory used by client-level logging.</param>
    /// <param name="registry">The MCP server registry for managing MCP server instances.</param>
    /// <param name="localToolCatalog">
    ///     The in-process tools registered in dependency injection that agents can bind alongside
    ///     MCP-server tools. The catalog is materialized on first use, so its tools never have to
    ///     exist when the factory is constructed.
    /// </param>
    /// <param name="diagnostics">
    ///     Runtime settings monitor for the diagnostics section: its switches are read when each
    ///     agent is built, so a change saved on the Settings page applies to agents built afterwards.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when any required dependency is <c>null</c>.</exception>
    public SentinelAgentFactory(IChatClientFactory chatClientFactory, IModelResolver modelResolver, ILoggerFactory loggerFactory, IMcpServerRegistry registry, ILocalToolCatalog localToolCatalog, IOptionsMonitor<DiagnosticsOptions> diagnostics)
    {
        _chatClientFactory = chatClientFactory ?? throw new ArgumentNullException(nameof(chatClientFactory));
        _modelResolver = modelResolver ?? throw new ArgumentNullException(nameof(modelResolver));
        _loggerFactory = loggerFactory ?? throw new ArgumentNullException(nameof(loggerFactory));
        _logger = loggerFactory.CreateLogger<SentinelAgentFactory>();
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _localToolCatalog = localToolCatalog ?? throw new ArgumentNullException(nameof(localToolCatalog));
        _diagnosticsMonitor = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));

        // MCP tools only here: the local tool catalog is materialized on first use (see the
        // ILocalToolCatalog remarks) because the spawn-agent tool consumes this very factory.
        _builtToolCache = _registry.GetToolsFromCache();
        _registry.ToolCacheChanged += OnToolCacheChanged;

        List<string> toolNames = [.. _builtToolCache.Select(tool => tool.Name)];
        _logger.LogInformation("SentinelAgentFactory initialized with {ToolCount} MCP tool(s): {ToolNames}", toolNames.Count, string.Join(", ", toolNames));
        ReportNonConformingTools(toolNames);
    }








    /// <summary>
    ///     Creates an agent from the construction request: the preset supplies the role, instructions
    ///     and default tool groups, and the request's optional members override the details the call
    ///     site controls (name, description, task instructions, tool selection, response format).
    /// </summary>
    /// <param name="request">The construction request describing the preset and the call-site overrides.</param>
    /// <param name="cancellationToken">A token to cancel the construction.</param>
    /// <returns>The constructed agent.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the preset has no usable model card (a blocking gate condition) or when a
    ///     tool selection names an unregistered tool group.
    /// </exception>
    [Experimental("MAAI001")]
    public async Task<AIAgent> CreateAgentAsync(AgentCreationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        return await CreateAgentCoreAsync(request, cancellationToken).ConfigureAwait(false);
    }








    /// <summary>
    ///     Refreshes the tool cache by querying the MCP server registry for the latest tools.
    ///     This should be called when the MCP server registry changes (e.g., after servers are started).
    /// </summary>
    /// <remarks>
    ///     The refresh logs the merged tool count and names, and reports uncategorized and suspect tools so that the
    ///     naming-scheme conformance of the live catalogue is always visible after a change.
    /// </remarks>
    public void RefreshToolCache()
    {
        _builtToolCache = _registry.GetToolsFromCache();

        IReadOnlyList<AITool> localTools = _localToolCatalog.GetLocalTools();

        List<string> catalogNames = [.. _builtToolCache.Select(tool => tool.Name), .. localTools.Select(tool => tool.Name)];
        _logger.LogInformation("Tool cache refreshed: {ToolCount} tool(s) available: {ToolNames}", catalogNames.Count, string.Join(", ", catalogNames));
        ReportNonConformingTools(catalogNames);
    }








    /// <summary>
    ///     Constructs the final <see cref="AIAgent" /> from the configured chat client, resolved
    ///     toolset, composed instructions and response format.
    /// </summary>
    /// <param name="preset">The preset that supplies the agent identity and default tool groups.</param>
    /// <param name="modelProfile">The resolved model profile whose tuning parameters apply.</param>
    /// <param name="chatClient">The configured chat client that serves model requests.</param>
    /// <param name="toolSelection">The call-site tool selection, or <c>null</c> to bind the preset's default tool groups.</param>
    /// <param name="chatResponseFormat">The JSON response format to enforce, or <c>null</c> for free-form text.</param>
    /// <param name="instructions">The composed system instructions.</param>
    /// <returns>A fully configured <see cref="ChatClientAgent" />.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the tool selection kind is not supported.</exception>
    private ChatClientAgent BuildChatClientAgent(AgentPresetDefinition preset, ModelProfile modelProfile, IChatClient chatClient, AgentToolSelection? toolSelection, ChatResponseFormat? chatResponseFormat, string instructions)
    {
        IReadOnlyList<AITool> tools = ResolveTools(preset, toolSelection);

        ReasoningOptions options = new() { Effort = ReasoningEffort.Medium, Output = ReasoningOutput.Summary };



        ChatOptions chatOptions = new()
        {
                // A fresh conversation id is minted per agent; the id is not carried across agents or runs.
                ConversationId = Guid.NewGuid().ToString("N"),
                Instructions = instructions,
                Temperature = modelProfile.Temperature,
                MaxOutputTokens = modelProfile.MaxOutputTokens ?? 45000,
                TopP = modelProfile.TopP,
                TopK = modelProfile.TopK,
                FrequencyPenalty = null,
                PresencePenalty = null,
                Seed = 69,
                ModelId = modelProfile.ModelId,
                StopSequences = null,
                AllowMultipleToolCalls = true,
                ToolMode = ChatToolMode.Auto,
                Tools =
                [
                        .. tools
                ],
                AllowBackgroundResponses = null,
                ContinuationToken = null,
                RawRepresentationFactory = null,
                AdditionalProperties = null,
                ResponseFormat = chatResponseFormat,
                Reasoning = options
        };




        return new(chatClient, new ChatClientAgentOptions
        {
                Id = preset.AgentId,
                Name = preset.AgentName,
                Description = preset.Description,
                ChatOptions = chatOptions,
                ChatHistoryProvider = null,
                AIContextProviders = null,
                UseProvidedChatClientAsIs = false,
                AllowConcurrentInvocation = false,
                ClearOnChatHistoryProviderConflict = false,
                WarnOnChatHistoryProviderConflict = false,
                ThrowOnChatHistoryProviderConflict = false,
                RequirePerServiceCallChatHistoryPersistence = false,
                EnableMessageInjection = false,
                DisableApprovalNotRequiredFunctionBypassing = false,
                DisableApprovalResponseBinding = false
        });
    }








    /// <summary>
    ///     Builds the merged MCP and local tool catalog keyed by tool name.
    /// </summary>
    /// <returns>The merged catalog. The returned dictionary is not cached and is safe to mutate.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when a local tool collides with any other tool, which is always a code defect.
    /// </exception>
    private Dictionary<string, AITool> BuildToolCatalog()
    {
        IReadOnlyList<AITool> localTools = _localToolCatalog.GetLocalTools();
        Dictionary<string, AITool> catalog = new(StringComparer.OrdinalIgnoreCase);

        foreach (AITool tool in _builtToolCache)
        {
            if (!catalog.TryAdd(tool.Name, tool))
            {
                // Two MCP servers advertising the same tool name is external configuration, not a
                // code defect, so the first registration wins instead of aborting the workflow.
                _logger.LogWarning("The MCP tool name '{ToolName}' is advertised by more than one MCP server; the first registration is used.", tool.Name);
            }
        }

        foreach (AITool tool in localTools)
        {
            if (!catalog.TryAdd(tool.Name, tool))
            {
                // A local tool that collides with any other tool is a code defect and must fail fast.
                throw new InvalidOperationException($"The local tool '{tool.Name}' collides with another MCP or local tool. Local tool names must be unique.");
            }
        }

        return catalog;
    }








    /// <summary>
    ///     Shared implementation for creating an <see cref="AIAgent" /> from a construction request:
    ///     preset resolution, name and description overrides, model resolution, chat client
    ///     construction with logging, instruction composition, toolset resolution, and diagnostics.
    /// </summary>
    /// <param name="request">The construction request describing the preset and the call-site overrides.</param>
    /// <param name="cancellationToken">A token to cancel the construction.</param>
    /// <returns>The constructed agent.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the preset has no usable model card (a blocking gate condition) or when a
    ///     tool selection names an unregistered tool group.
    /// </exception>
    [Experimental("MAAI001")]
    private async Task<AIAgent> CreateAgentCoreAsync(AgentCreationRequest request, CancellationToken cancellationToken = default)
    {
        AgentPresetDefinition preset = AgentPresetDefinition.FromName(request.Preset);

        // Overrides are applied as record edits; the resolved preset is never mutated in place.
        if (request.AgentName is not null || request.AgentDescription is not null)
        {
            preset = preset with
            {
                    AgentName = request.AgentName ?? preset.AgentName,
                    Description = request.AgentDescription ?? preset.Description
            };
        }

        // Cards are decisions, not defaults: a preset without a usable card is a blocking gate
        // condition the operator resolves on the Model Configuration page, never a hidden fallback.
        ModelProfile modelProfile = _modelResolver.ResolveByPreset(preset)
                ?? throw new InvalidOperationException($"The preset '{preset.AgentName}' has no usable model card. Bind a card to the binding key '{preset.ModelCardAlias ?? preset.AgentName}' on the Model Configuration page before this agent can be constructed.");

        IChatClient chatClient = _chatClientFactory.CreateChatClient(modelProfile);

        // System-level instructions carry more weight in the reasoning than user-level chat messages,
        // which are suggestions in comparison.
        string instructions = ComposeInstructions(preset.DefaultSystemInstructions, preset.RoleInstructions, request.TaskInstructions);

        _logger.LogInformation("Creating agent '{AgentName}' with tool selection {ToolSelection}.", preset.AgentName, request.ToolSelection?.ToString() ?? "preset default");

        // Diagnostic opt-in switches come from the Diagnostics section of the runtime settings
        // document and are read at each creation, so a change saved on the Settings page applies
        // to every agent built from here on.
        DiagnosticsOptions diagnostics = _diagnosticsMonitor.CurrentValue;

        AIAgent builtAgent;
        if (diagnostics.ChatClientLoggingEnabled)
        {
            // =====  USE ONLY FOR TESTING AGENT BEHAVIOR, NOT FOR PRODUCTION LOGGING =====
            IChatClient loggingClient = chatClient.AsBuilder().UseLogging(_loggerFactory).Build();
            builtAgent = BuildChatClientAgent(preset, modelProfile, loggingClient, request.ToolSelection, request.ResponseFormat, instructions);
        }
        else
        {
            builtAgent = BuildChatClientAgent(preset, modelProfile, chatClient, request.ToolSelection, request.ResponseFormat, instructions);
        }

        if (diagnostics.OpenTelemetryTracingEnabled)
        {
            builtAgent = builtAgent.AsBuilder().UseOpenTelemetry().Build();
        }

        _logger.LogInformation("Agent '{AgentName}' created successfully.", preset.AgentName);
        return builtAgent;
    }








    /// <summary>
    ///     Composes the agent's system instructions from the segments the preset declares and the
    ///     task segment the call site appends. Null and whitespace segments are dropped, and the
    ///     remaining segments are joined with an explicit newline so a segment can never merge into
    ///     the words of the one before it.
    /// </summary>
    private static string ComposeInstructions(string? defaultSystemInstructions, string? roleInstructions, string? taskInstructions)
    {
        string[] segments = [defaultSystemInstructions, roleInstructions, taskInstructions];

        return string.Join("\n", segments.Where(segment => !string.IsNullOrWhiteSpace(segment)));
    }








    /// <summary>
    ///     Handles a change notification from the MCP server registry by refreshing the tool cache.
    /// </summary>
    private void OnToolCacheChanged()
    {
        RefreshToolCache();
    }








    /// <summary>
    ///     Reports catalogue tools that do not conform to the tool group naming scheme so the condition is visible
    ///     instead of silently changing reachability.
    /// </summary>
    /// <param name="toolNames">The live catalogue of tool names to test.</param>
    /// <remarks>
    ///     Uncategorized tools (foreign to the naming convention) are a warning and stay reachable by explicit name.
    ///     Suspect tools (they carry the <c>sc_</c> root but no registered group claims them) are an error with as
    ///     much detail as possible: the condition may be a typo, but it may also indicate a malicious tool added to
    ///     the MCP server, and suspect tools are excluded from every grouping and from resolution by name.
    /// </remarks>
    private void ReportNonConformingTools(IEnumerable<string> toolNames)
    {
        IEnumerable<string> enumerable = toolNames.ToList();
        IReadOnlyList<string> uncategorized = AgentToolGroupCatalog.Uncategorized(enumerable);

        if (uncategorized.Count > 0)
        {
            _logger.LogWarning("{Count} tool(s) carry no registered tool group prefix: {Tools}. They are excluded from every grouping and remain reachable by explicit name only.", uncategorized.Count, string.Join(", ", uncategorized));
        }

        IReadOnlyList<string> suspect = AgentToolGroupCatalog.Suspect(enumerable);

        if (suspect.Count > 0)
        {
            _logger.LogError("{Count} suspect tool(s) carry the '{PrefixRoot}' root but no registered tool group claims them: {Tools}. They may be misnamed on the MCP server or malicious. Suspect tools are excluded from every grouping and from resolution by name, so they are unreachable. Registered groups: {RegisteredGroups}.", suspect.Count, AgentToolGroup.NamePrefixRoot, string.Join(", ", suspect), string.Join(", ", AgentToolGroupCatalog.Names));
        }
    }








    /// <summary>
    ///     Resolves every tool claimed by a registered tool group prefix against the merged MCP and local tool catalogue.
    /// </summary>
    /// <returns>The claimed tools ordered for deterministic construction, or an empty toolset when nothing is claimed.</returns>
    /// <remarks>
    ///     The <see cref="AgentToolSelectionKind.All" /> selection is a debug catch-all: it binds only the tools that
    ///     carry a registered group prefix, never the uncategorized or suspect tools.
    /// </remarks>
    private IReadOnlyList<AITool> ResolveAllTools()
    {
        Dictionary<string, AITool> catalog = BuildToolCatalog();
        IReadOnlyList<string> claimed = AgentToolGroupCatalog.Claimed(catalog.Keys);

        if (claimed.Count == 0)
        {
            _logger.LogWarning("The {SelectionKind} tool selection resolved to zero tools against a catalogue of {ToolCount} tool(s). The agent is built with an empty toolset.", AgentToolSelectionKind.All, catalog.Count);

            return [];
        }

        return [.. claimed.Order(StringComparer.OrdinalIgnoreCase).Select(toolName => catalog[toolName])];
    }








    /// <summary>
    ///     Resolves the tools claimed by the supplied group names against the merged MCP and local tool catalogue.
    /// </summary>
    /// <param name="groupNames">The case-insensitive group names whose tools should be bound.</param>
    /// <returns>The union of the group tools, de-duplicated by name and ordered for deterministic construction.</returns>
    /// <remarks>
    ///     Names are resolved by <see cref="AgentToolGroupCatalog.Resolve" />, which expands the reserved
    ///     'All' alias to every registered group and treats an unknown name as a preset or call-site
    ///     configuration defect that throws. A registered group whose prefix claims zero live tools is a soft
    ///     warning: the group can legitimately be empty when the MCP server that owns it is not loaded, and the
    ///     agent is built without that group's tools.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Thrown when a group name is not registered.</exception>
    private IReadOnlyList<AITool> ResolveGroupTools(IReadOnlyList<string> groupNames)
    {
        if (groupNames.Count == 0)
        {
            return [];
        }

        Dictionary<string, AITool> catalog = BuildToolCatalog();
        IReadOnlyList<AgentToolGroup> groups = AgentToolGroupCatalog.Resolve(groupNames);

        HashSet<string> selected = new(StringComparer.OrdinalIgnoreCase);

        foreach (string toolName in catalog.Keys)
        {
            if (groups.Any(group => group.Claims(toolName)))
            {
                _ = selected.Add(toolName);
            }
        }

        if (selected.Count == 0)
        {
            _logger.LogWarning("The group tool selection [{Groups}] resolved to zero tools against a catalogue of {ToolCount} tool(s). The agent is built with an empty toolset.", string.Join(", ", groupNames), catalog.Count);

            return [];
        }

        return [.. selected.Order(StringComparer.OrdinalIgnoreCase).Select(toolName => catalog[toolName])];
    }








    /// <summary>
    ///     Resolves an explicit list of tool names against the merged MCP and local tool catalog.
    /// </summary>
    /// <param name="toolNames">The case-insensitive tool names requested by the call site.</param>
    /// <returns>The resolved tools in the requested order, skipping tools that cannot be bound.</returns>
    /// <remarks>
    ///     <para>
    ///         An unknown name is logged as a warning and skipped rather than thrown: name-based resolution is a
    ///         development convenience and a missing name must not abort agent construction.
    ///     </para>
    ///     <para>
    ///         A suspect name — it carries the <c>sc_</c> root but no registered group claims it — is logged as an
    ///         error with maximum detail and is never bound: it is either a naming defect or a malicious tool, and
    ///         suspect tools are unreachable by design.
    ///     </para>
    ///     <para>
    ///         An uncategorized name — foreign to the naming convention — is bound when explicitly requested so the
    ///         call site decides whether to use it.
    ///     </para>
    /// </remarks>
    private IReadOnlyList<AITool> ResolveNamedTools(IReadOnlyList<string> toolNames)
    {
        Dictionary<string, AITool> catalog = BuildToolCatalog();
        List<AITool> resolved = new(toolNames.Count);

        foreach (string toolName in toolNames)
        {
            if (!catalog.TryGetValue(toolName, out AITool? tool))
            {
                string available = string.Join(", ", catalog.Keys.Order(StringComparer.OrdinalIgnoreCase));
                _logger.LogWarning("The requested tool '{ToolName}' is not registered in the MCP or local tool catalog and is skipped. Available tools: {AvailableTools}.", toolName, available);
                continue;
            }

            if (AgentToolGroupCatalog.IsSuspect(tool.Name))
            {
                _logger.LogError("Refusing to bind suspect tool '{ToolName}': the name carries the '{PrefixRoot}' root but no registered tool group claims it. The tool may be misnamed on the MCP server or malicious. Suspect tools are excluded from every grouping and from resolution by name, so they are unreachable. Registered groups: {RegisteredGroups}.", tool.Name, AgentToolGroup.NamePrefixRoot, string.Join(", ", AgentToolGroupCatalog.Names));
                continue;
            }

            resolved.Add(tool);
        }

        return resolved;
    }








    /// <summary>
    /// Resolves the tools associated with an agent based on the provided preset and tool selection.
    /// </summary>
    /// <param name="preset">
    /// The <see cref="AgentPresetDefinition"/> that defines the default tool groups to apply when no specific selection is provided.
    /// </param>
    /// <param name="toolSelection">
    /// The <see cref="AgentToolSelection"/> specifying the tools to bind to the agent, or <c>null</c> to use the default tool groups from the preset.
    /// </param>
    /// <returns>
    /// A read-only list of <see cref="AITool"/> representing the tools to bind to the agent. 
    /// The returned list is never <c>null</c>, though it may be empty.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the kind of tool selection specified in <paramref name="toolSelection"/> is not supported.
    /// </exception>
    private IReadOnlyList<AITool> ResolveTools(AgentPresetDefinition preset, AgentToolSelection? toolSelection)
    {
        ArgumentNullException.ThrowIfNull(preset);

        if (toolSelection is null)
        {
            IReadOnlyList<string> presetGroups = preset.ToolGroups;

            return presetGroups.Count == 0 ? [] : ResolveGroupTools(presetGroups);
        }

        return toolSelection.Kind switch
        {
                AgentToolSelectionKind.None => [],
                AgentToolSelectionKind.All => ResolveAllTools(),
                AgentToolSelectionKind.Named => ResolveNamedTools(toolSelection.ToolNames),
                AgentToolSelectionKind.Groups => ResolveGroupTools(toolSelection.Groups),
                _ => throw new InvalidOperationException($"Unsupported tool selection kind '{toolSelection.Kind}'.")
        };
    }
}
