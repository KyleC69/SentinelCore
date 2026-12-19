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
    ///     and event routing. Must be globally unique.
    /// </summary>
    public required string AgentId { get; init; }

    /// <summary>
    ///     Gets the unique agent name identifier.
    /// </summary>
    public required string AgentName { get; init; }

    /// <summary>
    ///     The innermost core system instructions are always applied, these must not be overridden ever.
    ///     They compose the leading segment of the agent's composed system instructions, before the role
    ///     and task segments, so no other instruction text precedes them. They carry the most weight in the reasoning.
    ///     These are intentionally broad but targeted to ground the agent in how the platform is currently configured and what
    ///     it is expected to do.
    ///     This improves the agent's ability to reason about the platform and its capabilities, and to make decisions that are
    ///     consistent with the platform's intended use and ultimately speeds up performance.
    ///     Without these the agent is more likely to hallucinate, may stall, and may make decisions that are inconsistent with
    ///     the platform's intended use.
    /// </summary>
    public string? DefaultSystemInstructions { get; init; }



    public required string Description { get; init; }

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

    public string? RoleInstructions { get; init; }



    /// <summary>
    ///     Gets the tool groups whose prefixes supply this agent's default toolset.
    /// </summary>
    /// <remarks>
    ///     Group names are resolved against <see cref="Abstractions.AgentToolGroupCatalog" /> when the agent is
    ///     built. An unknown name is a preset defect and throws. The reserved alias 'All' expands to every
    ///     registered group. An empty list is legal and binds no tools, which is how tool-free roles such as
    ///     the Manager are declared. A call-site <see cref="Abstractions.AgentToolSelection" />
    ///     replaces this default entirely rather than adding to it.
    /// </remarks>
    public IReadOnlyList<string> ToolGroups { get; init; } = [];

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
                DefaultSystemInstructions = AgentInstructionConstants.CURRENT_PLATFORM_DOMAIN_S
        };
    }








    /// <summary>
    ///     Defines the aggregator role for an agent, responsible for collecting and collating information while performing
    ///     auxiliary tasks and supporting core workflow operations.
    /// </summary>
    /// <remarks>
    ///     The aggregator instantiates the team's final report author in the group orchestration workflow. The report
    ///     author composes the report from the team's output and carries no case lifecycle tools: its declared
    ///     tool groups exclude the CaseWork group the case tools belong to; case surfaces are owned by the
    ///     Core and the Case Flow Engine.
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
                DefaultSystemInstructions = AgentInstructionConstants.CURRENT_PLATFORM_DOMAIN_S
        };
    }








    /// <summary>
    /// Creates an <see cref="AgentPresetDefinition"/> instance based on the specified <paramref name="presetName"/>.
    /// </summary>
    /// <param name="presetName">
    /// The <see cref="AgentPreset"/> value representing the type of agent preset to create.
    /// </param>
    /// <returns>
    /// An <see cref="AgentPresetDefinition"/> corresponding to the specified <paramref name="presetName"/>.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when the specified <paramref name="presetName"/> is not a valid <see cref="AgentPreset"/> value.
    /// </exception>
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
    /// Factory method for creating a Manager/orchestrator agent preset definition.
    /// </summary>
    /// <param name="name">
    /// Optional name for the Manager agent. Defaults to "GroupManagerAgent" if not provided.
    /// </param>
    /// <param name="id">
    /// Optional identifier for the Manager agent. Defaults to "GroupManagerAgent" if not provided.
    /// </param>
    /// <returns>
    /// An instance of <see cref="AgentPresetDefinition"/> configured as a Manager/orchestrator agent.
    /// </returns>
    /// <remarks>
    /// Manager agents are responsible for coordinating Magnetic Group Orchestration workflows. 
    /// They use the manager model and logging only. The preset declares no tool groups, so an
    /// agent built from it without a call-site tool selection binds none.
    /// </remarks>
    public static AgentPresetDefinition ManagerRole(string? name = null, string? id = null)
    {
        return new()
        {
                AgentName = name ?? "GroupManagerAgent",
                AgentId = id ?? "GroupManagerAgent",
                Description = "Manager/orchestrator agent responsible for coordinating Magentic Group Orchestration workflows.",
                ToolGroups = [],
                ModelCardAlias = "ManagerAgent",
                RoleInstructions = AgentInstructionConstants.MAG_MANAGER_INSTRUCTIONS,
                DefaultSystemInstructions = AgentInstructionConstants.CURRENT_PLATFORM_DOMAIN_S
        };
    }








    /// <summary>
    /// Defines the report writer role for an agent, responsible for compiling data and generating reports from
    /// unstructured data.
    /// </summary>
    /// <param name="name">Optional custom name for the report writer agent. Defaults to "ReportWriterAgent" if not provided.</param>
    /// <param name="id">Optional custom identifier for the report writer agent. Defaults to "ReportWriterAgent" if not provided.</param>
    /// <returns>
    /// An instance of <see cref="AgentPresetDefinition"/> configured for the report writer role.
    /// </returns>
    /// <remarks>
    /// The report writer composes the report from the team's output and carries no case lifecycle tools: its
    /// declared tool groups (WebResearch, Knowledge) exclude the CaseWork group the case tools belong to;
    /// case surfaces are owned by the Core and the Case Flow Engine.
    /// </remarks>
    private static AgentPresetDefinition ReportWriterRole(string? name = null, string? id = null)
    {
        return new()
        {
                AgentId = id ?? "ReportWriterAgent",
                AgentName = name ?? "ReportWriterAgent",
                Description = "Agent responsible for compiling data and generating reports from unstructured data.",
                ToolGroups = ["WebResearch", "Knowledge"],
                ModelCardAlias = "ReportWriterAgent",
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
                RoleInstructions = AgentInstructionConstants.SAFETY_AGENT_INSTRUCTIONS,
                DefaultSystemInstructions = AgentInstructionConstants.CURRENT_PLATFORM_DOMAIN_S
        };
    }








    /// <summary>
    /// Factory method for creating a general-purpose utility agent preset definition.
    /// </summary>
    /// <param name="name">
    /// Optional name for the utility agent. If not provided, defaults to "UtilityAgent".
    /// </param>
    /// <param name="id">
    /// Optional identifier for the utility agent. If not provided, defaults to "UtilityAgent".
    /// </param>
    /// <returns>
    /// An <see cref="AgentPresetDefinition"/> instance configured for a utility agent.
    /// </returns>
    /// <remarks>
    /// Utility agents are designed to perform auxiliary tasks and support core workflow operations.
    /// They utilize the utility model and logging, and are equipped with a comprehensive set of tool groups
    /// including execution, persistence, forensics, memory inspection, identity, network access, cryptography,
    /// hardening, configuration, hardware, utilities, and web research.
    /// </remarks>
    public static AgentPresetDefinition UtilityRole(string? name = null, string? id = null)
    {
        return new()
        {
                AgentId = id ?? "UtilityAgent",
                AgentName = name ?? "UtilityAgent",
                Description = "Utility agent responsible for performing auxiliary tasks and supporting core workflow operations.",
                ToolGroups = ["Execution", "Persistence", "Forensics", "MemoryInspection", "Identity", "NetworkAccess", "Cryptography", "Hardening", "Configuration", "Hardware", "Utilities", "WebResearch"],
                ModelCardAlias = "UtilityAgent",
                RoleInstructions = AgentInstructionConstants.UTILITY_AGENT_INSTRUCTIONS,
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
                DefaultSystemInstructions = AgentInstructionConstants.CURRENT_PLATFORM_DOMAIN_S
        };
    }










    




    
}
