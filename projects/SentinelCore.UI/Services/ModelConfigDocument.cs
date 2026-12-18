// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         ModelConfigDocument.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using System.Text.Json.Serialization;

using SentinelCore.Contracts.Contracts;




namespace SentinelCore.UI.Services;





/// <summary>
///     Represents the persisted configuration document for models, containing the card per preset
///     (keyed by the alias the preset binds through) and the platform's single embedding card.
/// </summary>
public sealed class ModelConfigDocument
{

    /// <summary>
    ///     Model cards keyed by the binding alias. This is the single source of truth consulted by
    ///     <see cref="SentinelCore.Orchestrations.Agents.IModelResolver" /> when constructing agents, because
    ///     the preset's own card wins only when a call site bound one explicitly.
    /// </summary>
    [JsonPropertyName("modelCards")]
    public IDictionary<string, ModelProfile> ModelCards { get; set; } = new Dictionary<string, ModelProfile>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    ///     The platform's single embedding card. It warrants the platform embedding dimension and serves
    ///     every vector consumer; unset, the platform degrades.
    /// </summary>
    [JsonPropertyName("embeddingModel")]
    public ModelProfile? EmbeddingModel { get; set; }
}
