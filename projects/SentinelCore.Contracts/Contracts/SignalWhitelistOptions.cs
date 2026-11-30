// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         SignalWhitelistOptions.cs
// Author: Kyle L. Crowder
// Build Num:  112518



namespace SentinelCore.Contracts.Contracts;





/// <summary>
///     Configuration for the optional <see cref="CaseFlow.Signal" /> whitelist component.
/// </summary>
/// <remarks>
///     <para>
///         The whitelist is an OPTIONAL component: when <see cref="Enabled" /> is <c>false</c> the workflow behaves
///         exactly as it did before the component existed, and the system runs without it.
///     </para>
///     <para>
///         The component fails OPEN by design. If embedding generation or the whitelist store is unavailable, the
///         signal continues to normal investigation rather than being suppressed. Only trust boundaries
///         (provenance, safety) fail closed.
///     </para>
/// </remarks>
public sealed class SignalWhitelistOptions
{

    /// <summary>
    ///     Gets or sets a value indicating whether the whitelist gate suppresses matching signals.
    ///     Defaults to <c>true</c>; set to <c>false</c> to disable the component entirely.
    /// </summary>
    public bool Enabled { get; set; } = true;





    /// <summary>
    ///     Gets or sets the minimum cosine similarity, between zero and one, for a signal to be considered
    ///     whitelisted by embedding. Verbose signals need a high threshold to avoid silencing a near-miss that
    ///     deserves investigation.
    /// </summary>
    public double SimilarityThreshold { get; set; } = 0.92;





    /// <summary>
    ///     Gets or sets the identifier of the embedding model used to vectorise signals.
    /// </summary>
    /// <remarks>
    ///     Vectors produced by different models are not comparable. Entries stored with a different model
    ///     identifier are ignored during matching and reported as a miss.
    /// </remarks>
    public string EmbeddingModelId { get; set; } = "nomic-embed-text";





    /// <summary>
    ///     Gets or sets the endpoint of the Ollama instance that hosts the embedding model.
    /// </summary>
    public string EmbeddingEndpoint { get; set; } = "http://127.0.0.1:11434";





    /// <summary>
    ///     Gets or sets the identity recorded as the author of whitelist entries changed from the operator UI.
    /// </summary>
    public string OperatorIdentity { get; set; } = "Operator";

}
