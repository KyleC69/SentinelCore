// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         AgentPresetDefinition.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using SentinelCore.Contracts.Contracts;




namespace SentinelCore.Orchestrations.Agents.AgentPresets;





/// <summary>
///     Immutable declaration of an agent role's construction-time configuration.
///     This is pure data — it declares WHAT infrastructure the agent needs,
///     not HOW to invoke it. Invocation concerns (instructions, response format)
///     belong to the executor call site, not the preset.
///     <para>
///         Presets are the single source of truth for an agent's default configuration.
///         Executors may override instructions and response format at invocation time
///         via <see cref="IEnumerable{ChatMessage}" /> and <see cref="AgentRunOptions" />.
///     </para>
/// </summary>
public sealed record AgentPresetDefinition
{

    /// <summary>
    ///     Gets the unique, stable identifier for the agent. Suitable for lookup
    ///     and event routing. Must be globally unique. Each role preset has these set but can be overridden
    /// </summary>
    public required string AgentId { get; set; }

    /// <summary>
    ///     Gets the unique agent name identifier. This must match the name used
    /// </summary>
    public required string AgentName { get; set; }

    public AIContextProvider? ChatProvider { get; init; }

    /// <summary>
    ///     The innermost core system instructions are always applied, these must not be overridden ever.
    ///     They are to be attached at the base chat client level and are not to be overridden by any other system
    ///     instructions. They carry the most weight in the reasoning.
    ///     These are intentionally broad but targeted to ground the agent in how the platform is currently configured and what
    ///     it is expected to do.
    ///     This improves the agent's ability to reason about the platform and its capabilities, and to make decisions that are
    ///     consistent with the platform's intended use and ultimately speeds up performance.
    ///     Without these the agent is more likely to hallucinate, may stall, and may make decisions that are inconsistent with
    ///     the platform's intended use.
    /// </summary>
    public string? DefaultSystemInstructions { get; set; }



    public required string Description { get; set; }

    /// <summary>
    ///     Gets the model profile for this agent, which defines the specific model configuration to be used.
    ///     A call site may bind one explicitly; otherwise the preset resolves its card by
    ///     <see cref="ModelCardAlias" />, whose key names the entry in
    ///     <see cref="SentinelCoreSettings.ModelCards" />.
    /// </summary>
    public ModelProfile? ModelProfile { get; set; }

    /// <summary>
    ///     Gets the alias of the model card this preset binds through: the unique pointer used by the model
    ///     resolver to select the preset's card. When null the resolver binds the preset by its canonical
    ///     <see cref="AgentName" />. Multiple presets may share one alias to share one card.
    /// </summary>
    public string? ModelCardAlias { get; set; }

    public string? RoleInstructions { get; set; }



    /// <summary>
    ///     Gets the tool groups whose prefixes supply this agent's default toolset.
    /// </summary>
    /// <remarks>
    ///     Group names are resolved against <see cref="Abstractions.AgentToolGroupCatalog" /> when the agent is
    ///     built. An unknown name is a preset defect and throws. The reserved alias 'All' expands to every
    ///     registered group. An empty list is legal and binds no tools; the
    ///     Manager relies on this because the manager must never carry tools. A call-site
    ///     <see cref="Abstractions.AgentToolSelection" /> replaces this default entirely rather than adding to it.
    /// </remarks>
    public IReadOnlyList<string> ToolGroups { get; init; } = [];

    public bool UseChatHistory { get; init; }



    public bool UseContextEnrichers { get; init; }

    /// <summary>
    ///     Gets whether logging middleware should be applied to this agent's chat client.
    /// </summary>
    public bool UseLogging { get; init; } = true;

    /// <summary>
    ///     Gets whether pattern memory injection should be enabled for this agent.
    ///     Pattern memory is only applied to the Core agent.
    /// </summary>
    public bool UsePatternMemory { get; init; }

    /// <summary>
    ///     Gets whether RAG search tools should be included for this agent.
    /// </summary>
    public bool UseRagSearch { get; init; }








    private static AgentPresetDefinition AdversarialRole(string? name = null, string? id = null)
    {
        return new()
        {
                AgentId = id ?? "GenericWorkerAgent",
                AgentName = name ?? "GenericWorkerAgent",
                Description = "All purpose expert Windows Forensic Investigator. " + "This agent is responsible for performing investigative tasks and supporting core workflow operations.",
                ToolGroups = ["Execution", "Persistence", "Forensics", "MemoryInspection", "Identity", "NetworkAccess", "Cryptography", "Hardening", "Configuration", "Hardware", "Utilities", "WebResearch", "Knowledge"],
                RoleInstructions = null,
                ModelCardAlias = "AdversarialAgent",
                UseLogging = true,
                UsePatternMemory = false,
                UseRagSearch = false,
                UseContextEnrichers = false,
                UseChatHistory = true,
                DefaultSystemInstructions = AgentInstructionConstants.CURRENT_PLATFORM_DOMAIN_S
        };
    }








    /// <summary>
    ///     Defines the aggregator role for an agent, responsible for collecting and collating information while performing
    ///     auxiliary tasks and supporting core workflow operations.
    /// </summary>
    /// <remarks>
    ///     The aggregator instantiates the team's final report author in the group orchestration workflow. The report
    ///     author composes the report from the team's output and must never carry the case lifecycle tools; case
    ///     surfaces are owned by the Core and the Case Flow Engine.
    /// </remarks>
    /// <returns></returns>
    private static AgentPresetDefinition AggregatorRole()
    {
        return new()
        {
                AgentId = "AggregatorAgent",
                AgentName = "AggregatorAgent",
                Description = "Report writing agent responsible for collecting and collating information while performing auxiliary tasks and supporting core workflow operations.",
                ToolGroups = ["Utilities"],
                RoleInstructions = AgentInstructionConstants.AGGREGATOR_INSTRUCTIONS,
                ModelCardAlias = "AggregatorAgent",
                UseLogging = true,
                UsePatternMemory = false,
                UseRagSearch = false,
                UseContextEnrichers = false,
                UseChatHistory = true,
                DefaultSystemInstructions = AgentInstructionConstants.CURRENT_PLATFORM_DOMAIN_S
        };
    }








    public static AgentPresetDefinition ClassifierRole(string? id = null, string? name = null)
    {
        return new()
        {
                AgentId = id ?? "ClassifierAgent",
                AgentName = name ?? "ClassifierAgent",
                Description = "Agent responsible for classifying inputs. Primary usage is in complex workflow switching.",
                ToolGroups = [],
                ModelCardAlias = "ClassifierAgent",
                UseLogging = true,
                UsePatternMemory = false,
                UseRagSearch = false,
                UseContextEnrichers = false,
                RoleInstructions = AgentInstructionConstants.SENTINELCORE_OBJECTIVE_GEN,
                DefaultSystemInstructions = AgentInstructionConstants.CURRENT_PLATFORM_DOMAIN_S
        };
    }








    /// <summary>
    ///     Factory method for Core reasoning agents (TheCore, CoreChat).
    ///     Core agents use the frontier model, pattern memory, and logging.
    /// </summary>
    public static AgentPresetDefinition CoreRole(string? name = null, string? id = null)
    {
        return new()
        {
                AgentName = name ?? "TheCore",
                AgentId = id ?? "TheCore",
                Description = "Core reasoning agent responsible for advanced analytical tasks and operator support.",
                ToolGroups = ["Internal", "WebResearch", "Knowledge", "CaseWork"],
                ModelCardAlias = "TheCore",
                UsePatternMemory = true,
                UseLogging = true,
                UseRagSearch = true,
                UseContextEnrichers = true,
                RoleInstructions = AgentInstructionConstants.SENTINEL_CORE_INSTRUCTIONS,
                DefaultSystemInstructions = AgentInstructionConstants.CURRENT_PLATFORM_DOMAIN_S
        };
    }








    private static AgentPresetDefinition EvidenceCollectorRole(string? name = null, string? id = null)
    {
        return new()
        {
                AgentId = id ?? "GenericWorkerAgent",
                AgentName = name ?? "EvidenceCollectorAgent",
                Description = "All purpose expert Windows Forensic Investigator. " + "This agent is responsible for performing investigative tasks and supporting core workflow operations.",
                ToolGroups = ["Execution", "Persistence", "Forensics", "MemoryInspection", "Identity", "NetworkAccess", "Cryptography", "Hardening", "Configuration", "Hardware", "Utilities", "WebResearch"],
                RoleInstructions = null,
                ModelCardAlias = "EvidenceCollectorAgent",
                UseLogging = true,
                UsePatternMemory = false,
                UseRagSearch = false,
                UseContextEnrichers = false,
                UseChatHistory = false,
                DefaultSystemInstructions = AgentInstructionConstants.CURRENT_PLATFORM_DOMAIN_S
        };
    }








    /// <summary>
    ///     Builds the preset definition for a catalog entry. Public because the UI configuration gate and
    ///     the model configuration page enumerate the same catalog the runtime resolves by.
    /// </summary>
    public static AgentPresetDefinition FromName(AgentPreset presetName)
    {
        return presetName switch
        {
                AgentPreset.CoreAgent => CoreRole(),
                AgentPreset.ManagerAgent => ManagerRole(),
                AgentPreset.SafetyAgent => SafetyAgent(),
                AgentPreset.EvidenceCollectorRole => EvidenceCollectorRole(),
                AgentPreset.UtilityAgent => UtilityRole(),
                AgentPreset.ClassifierAgent => ClassifierRole(),
                AgentPreset.WorkerAgent => WorkerRole(),
                AgentPreset.AggregatorAgent => AggregatorRole(),
                AgentPreset.ReportWriterAgent => ReportWriterRole(),
                AgentPreset.AdversarialAgent => AdversarialRole(),
                _ => throw new ArgumentOutOfRangeException(nameof(presetName), presetName, null)
        };

    }








    /// <summary>
    ///     Factory method for Manager/orchestrator agents.
    ///     Manager agents use the manager model and logging only.
    ///     The Manager must not have tools.
    /// </summary>
    public static AgentPresetDefinition ManagerRole(string? name = null, string? id = null)
    {
        return new()
        {
                AgentName = name ?? "GroupManagerAgent",
                AgentId = id ?? "GroupManagerAgent",
                Description = "Manager/orchestrator agent responsible for coordinating Magentic Group Orchestration workflows.",
                ToolGroups = [],
                ModelCardAlias = "ManagerAgent",
                UseLogging = true,
                UsePatternMemory = false,
                UseRagSearch = true,
                UseContextEnrichers = false,
                UseChatHistory = true,
                RoleInstructions = AgentInstructionConstants.MAG_MANAGER_INSTRUCTIONS,
                DefaultSystemInstructions = AgentInstructionConstants.CURRENT_PLATFORM_DOMAIN_S
        };
    }








    /// <summary>
    ///     Defines the report writer role for an agent, responsible for compiling data and generating reports from
    ///     unstructured data.
    /// </summary>
    /// <remarks>
    ///     The report writer composes the report from the team's output and must never carry the case lifecycle
    ///     tools; case surfaces are owned by the Core and the Case Flow Engine.
    /// </remarks>
    /// <returns></returns>
    private static AgentPresetDefinition ReportWriterRole(string? name = null, string? id = null)
    {
        return new()
        {
                AgentId = id ?? "ReportWriterAgent",
                AgentName = name ?? "ReportWriterAgent",
                Description = "Agent responsible for compiling data and generating reports from unstructured data.",
                ToolGroups = ["WebResearch", "Knowledge"],
                ModelCardAlias = "ReportWriterAgent",
                UseLogging = true,
                UsePatternMemory = false,
                UseRagSearch = false,
                UseContextEnrichers = false,
                UseChatHistory = false,
                RoleInstructions = AgentInstructionConstants.AGGREGATOR_INSTRUCTIONS,
                DefaultSystemInstructions = AgentInstructionConstants.CURRENT_PLATFORM_DOMAIN_S
        };
    }








    public static AgentPresetDefinition SafetyAgent(string? id = null, string? name = null)
    {
        return new()
        {
                AgentId = id ?? "SafetyAgent",
                AgentName = name ?? "SafetyAgent",
                ModelProfile = null,
                Description = "Safety geared agent to operate within the system safties.",
                ToolGroups = ["Hardening", "Identity", "Configuration", "Utilities"],
                ModelCardAlias = "SafetyAgent",
                UseLogging = true,
                UsePatternMemory = false,
                UseRagSearch = false,
                UseContextEnrichers = false,
                RoleInstructions = AgentInstructionConstants.SAFETY_AGENT_INSTRUCTIONS,
                DefaultSystemInstructions = AgentInstructionConstants.CURRENT_PLATFORM_DOMAIN_S
        };
    }








    /// <summary>
    ///     Factory method for General-purpose utility agents.
    ///     Utility agents use the utility model and logging.
    /// </summary>
    public static AgentPresetDefinition UtilityRole(string? name = null, string? id = null)
    {
        return new()
        {
                AgentId = id ?? "UtilityAgent",
                AgentName = name ?? "UtilityAgent",
                Description = "Utility agent responsible for performing auxiliary tasks and supporting core workflow operations.",
                ToolGroups = ["Execution", "Persistence", "Forensics", "MemoryInspection", "Identity", "NetworkAccess", "Cryptography", "Hardening", "Configuration", "Hardware", "Utilities", "WebResearch"],
                ModelCardAlias = "UtilityAgent",
                UseLogging = true,
                UsePatternMemory = false,
                RoleInstructions = AgentInstructionConstants.UTILITY_AGENT_INSTRUCTIONS,
                UseRagSearch = false,
                UseContextEnrichers = false,
                DefaultSystemInstructions = AgentInstructionConstants.CURRENT_PLATFORM_DOMAIN_S
        };
    }








    private static AgentPresetDefinition WorkerRole(string? name = null, string? id = null)
    {
        return new()
        {
                AgentId = id ?? "GenericWorkerAgent",
                AgentName = name ?? "GenericWorkerAgent",
                Description = "All purpose expert Windows Forensic Investigator. " + "This agent is responsible for performing investigative tasks and supporting core workflow operations.",
                ToolGroups = ["Execution", "Knowledge", "Persistence", "Forensics", "MemoryInspection", "Identity", "NetworkAccess", "Cryptography", "Hardening", "Configuration", "Hardware", "Utilities", "WebResearch"],
                RoleInstructions = null,
                ModelCardAlias = "GenericWorkerAgent",
                UseLogging = true,
                UsePatternMemory = false,
                UseRagSearch = false,
                UseContextEnrichers = false,
                UseChatHistory = false,
                DefaultSystemInstructions = AgentInstructionConstants.CURRENT_PLATFORM_DOMAIN_S
        };
    }










    




    
}
