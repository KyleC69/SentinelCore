// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         RagSearchOptions.cs
// Author: Kyle L. Crowder
// Build Num:  121510



namespace SentinelCore.Contracts.Contracts;





/// <summary>
///     Configuration options for RAG (Retrieval-Augmented Generation) search functionality.
/// </summary>
public sealed partial class RagSearchOptions
{

    /// <summary>
    ///     Enables automatic context injection for relevant queries.
    /// </summary>
    public bool AutoInjectEnabled { get; set; } = true;

    /// <summary>
    ///     Whether to include the RAG context injector in the agent middleware pipeline.
    /// </summary>
    public bool ContextInjectorEnabled { get; set; } = true;

    /// <summary>
    ///     Enables or disables RAG search functionality globally.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    ///     List of agent roles that have RAG search enabled.
    ///     When empty, RAG is available to all agents.
    /// </summary>
    public IReadOnlyList<string> EnabledForAgentRoles { get; set; } = Array.Empty<string>();

    /// <summary>
    ///     Maximum total context size in characters for auto-injection.
    /// </summary>
    public int MaxContextSize { get; set; } = 4000;

    /// <summary>
    ///     Maximum number of results to return from a search.
    /// </summary>
    public int MaxResults { get; set; } = 5;

    /// <summary>
    ///     Keywords that indicate a query is likely relevant to the knowledge base.
    ///     Used for auto-injection decision making.
    /// </summary>
    public IReadOnlyList<string> RelevanceKeywords { get; set; } = new[] { "knowledge", "documentation", "policy", "procedure", "guideline", "manual", "reference", "specification", "standard", "best practice" };

    /// <summary>
    ///     Minimum relevance score threshold (0.0 to 1.0) for auto-injection.
    ///     Results below this threshold will not be automatically injected.
    /// </summary>
    public double RelevanceThreshold { get; set; } = 0.5;

    /// <summary>
    ///     Whether the RAG tool (on-demand search) is enabled for agents.
    ///     When false, agents can only use auto-injected context.
    /// </summary>
    public bool ToolEnabled { get; set; } = true;

    /// <summary>
    ///     Indicates whether vector search is available (requires embedding provider).
    /// </summary>
    public bool VectorSearchEnabled { get; set; }
}
