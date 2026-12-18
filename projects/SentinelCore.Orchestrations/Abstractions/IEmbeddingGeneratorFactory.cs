// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         IEmbeddingGeneratorFactory.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using Microsoft.Extensions.AI;

using SentinelCore.Contracts.Contracts;





namespace SentinelCore.Orchestrations.Abstractions;





/// <summary>
///     Defines the contract for creating embedding generators from model cards.
/// </summary>
/// <remarks>
///     The embedding seam of the provider factory, beside the chat seam of
///     <see cref="IChatClientFactory" />: one construction path serves every provider, and each provider
///     either produces the capability or refuses at build time with the capability named. Cards that mix
///     providers per function pass through the same instance as chat cards.
/// </remarks>
public interface IEmbeddingGeneratorFactory
{
    /// <summary>
    ///     Creates an embedding generator based on the model card.
    /// </summary>
    /// <param name="model">The model card containing provider, endpoint, credentials, and embedding model id.</param>
    /// <returns>An <see cref="IEmbeddingGenerator{string, Embedding{float}}" /> for the card's provider.</returns>
    /// <exception cref="NotSupportedException">
    ///     Thrown when the provider named by the card does not offer embedding capability.
    /// </exception>
    /// <remarks>
    ///     The returned generator shares the factory's transport. The caller uses it and discards it; it is
    ///     never disposed by the caller and never closes the shared endpoint connection.
    /// </remarks>
    IEmbeddingGenerator<string, Embedding<float>> CreateEmbeddingGenerator(ModelProfile model);
}
