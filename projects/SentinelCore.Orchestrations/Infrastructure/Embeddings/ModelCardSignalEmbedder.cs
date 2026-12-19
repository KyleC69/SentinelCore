// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ModelCardSignalEmbedder.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

using SentinelCore.Contracts;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Agents;





namespace SentinelCore.Orchestrations.Infrastructure.Embeddings;





/// <summary>
///     Produces signal embeddings through the platform's single embedding card, built by the provider
///     factory like every other model client.
/// </summary>
/// <remarks>
///     <para>
///         The embedder is a fail-open seam: it returns <c>null</c> instead of throwing when no vector can
///         be produced, and every failure — missing card, unbuildable capability, empty or wrong-width
///         vector, provider error — is reported to <see cref="IEmbeddingCardHealth" />, which the model
///         gate reads to raise system degradation. A signal the embedder cannot vector is skipped and
///         counted, never blocked.
///     </para>
///     <para>
///         The card is enforced empirically: a vector is returned only when it carries exactly
///         <see cref="EmbeddingDimensions.VectorDimension" /> components. The embedder never alters the
///         signal text it is given; it only derives a vector from it.
///     </para>
/// </remarks>
public sealed class ModelCardSignalEmbedder : ISignalEmbedder
{
    private readonly IEmbeddingCardHealth _health;
    private readonly IEmbeddingGeneratorFactory _factory;
    private readonly ILogger<ModelCardSignalEmbedder> _logger;
    private readonly object _generatorLock = new();
    private readonly IModelResolver _resolver;
    private string _activeModelId = string.Empty;
    private string _cardIdentity = string.Empty;
    private IEmbeddingGenerator<string, Embedding<float>>? _generator;





    /// <summary>
    ///     Initializes a new instance of the <see cref="ModelCardSignalEmbedder" /> class.
    /// </summary>
    /// <param name="resolver">The model resolver, the single authority for the embedding card.</param>
    /// <param name="factory">The provider factory that builds the embedding generator.</param>
    /// <param name="health">The shared health recorder the model gate reads.</param>
    /// <param name="logger">The logger for embedding diagnostics.</param>
    public ModelCardSignalEmbedder(IModelResolver resolver, IEmbeddingGeneratorFactory factory, IEmbeddingCardHealth health, ILogger<ModelCardSignalEmbedder> logger)
    {
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        _health = health ?? throw new ArgumentNullException(nameof(health));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }





    /// <summary>
    ///     The identifier of the embedding model producing the current vectors, or an empty string while
    ///     no generator exists.
    /// </summary>
    public string ModelId
    {
        get { lock (_generatorLock) { return _generator is null ? string.Empty : _activeModelId; } }
    }





    /// <summary>
    ///     Produces the vector for the signal text through the platform's embedding card. Returns
    ///     <c>null</c>, with the reason recorded on the card health, when there is no usable card, the
    ///     vector is empty or the wrong width, or the provider fails; caller cancellation propagates.
    /// </summary>
    /// <param name="signalText">The signal text exactly as received from its source.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The embedding vector, or <c>null</c> when no vector could be produced.</returns>
    public async Task<float[]?> TryEmbedAsync(string signalText, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(signalText))
        {
            return null;
        }

        ModelProfile? card = _resolver.ResolveEmbeddingCard();
        if (card is null)
        {
            _health.ReportProblem("No embedding card is configured; set it on the Model Configuration page to restore vector capabilities.");
            return null;
        }

        if (string.IsNullOrWhiteSpace(card.ModelId))
        {
            _health.ReportProblem("The embedding card names no model; an unnamed card is a gate condition, not a default.");
            return null;
        }

        IEmbeddingGenerator<string, Embedding<float>>? generator = GetOrBuildGenerator(card);
        if (generator is null)
        {
            // The health recorder already carries the reason.
            return null;
        }

        try
        {
            ReadOnlyMemory<float> vector = await generator.GenerateVectorAsync(signalText, cancellationToken: cancellationToken).ConfigureAwait(false);

            if (vector.IsEmpty)
            {
                _health.ReportProblem($"The embedding model '{card.ModelId}' returned an empty vector.");
                return null;
            }

            if (vector.Length != EmbeddingDimensions.VectorDimension)
            {
                _health.ReportProblem($"The embedding model '{card.ModelId}' emitted {vector.Length} components; the platform warrants {EmbeddingDimensions.VectorDimension}. Choose a model that emits the platform dimension.");
                return null;
            }

            _health.ReportHealthy(card.ModelId);
            return vector.ToArray();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Caller-initiated cancellation must propagate.
            throw;
        }
        catch (Exception ex)
        {
            _health.ReportProblem($"The embedding model '{card.ModelId}' failed to embed a signal: {ex.Message}");
            return null;
        }
    }





    /// <summary>
    ///     Builds the embedding generator for the card, rebuilding only when the card's identity changes: an
    ///     edited card is picked up on the next attempt without an app restart.
    /// </summary>
    /// <param name="card">The embedding card to build against.</param>
    /// <returns>A usable generator, or <c>null</c> when the card cannot be built — the health recorder carries why.</returns>
    /// <remarks>
    ///     Generators share the provider factory's transport and are never disposed here: the factory owns
    ///     the endpoint connections. A rebuild replaces the reference and leaves the old transport to the
    ///     factory, which is shared with chat cards on the same endpoint.
    /// </remarks>
    private IEmbeddingGenerator<string, Embedding<float>>? GetOrBuildGenerator(ModelProfile card)
    {
        string identity = $"{card.Provider}|{card.Endpoint}|{card.ModelId}|{card.ApiKey ?? string.Empty}|{card.ExecutionProvider ?? string.Empty}";

        lock (_generatorLock)
        {
            if (_generator is not null && _cardIdentity == identity)
            {
                return _generator;
            }
        }

        try
        {
            IEmbeddingGenerator<string, Embedding<float>> built = _factory.CreateEmbeddingGenerator(card);
            lock (_generatorLock)
            {
                _cardIdentity = identity;
                _activeModelId = card.ModelId!;
                _generator = built;
            }

            _logger.LogInformation("Embedding generator built for model {ModelId} via {Provider} at {Endpoint}.", card.ModelId, card.Provider, card.Endpoint ?? "(provider default)");
            return built;
        }
        catch (NotSupportedException nse)
        {
            _health.ReportProblem($"The embedding card's provider cannot serve embeddings: {nse.Message}");
            return null;
        }
        catch (Exception ex)
        {
            _health.ReportProblem($"The embedding generator could not be built for model '{card.ModelId}': {ex.Message}");
            return null;
        }
    }
}
