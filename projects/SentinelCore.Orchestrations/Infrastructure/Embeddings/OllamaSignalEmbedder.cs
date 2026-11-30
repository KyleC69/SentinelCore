// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         OllamaSignalEmbedder.cs
// Author: Kyle L. Crowder
// Build Num:  112518



using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using OllamaSharp;

using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Abstractions;



namespace SentinelCore.Orchestrations.Infrastructure.Embeddings;





/// <summary>
///     Produces signal embeddings with an Ollama-hosted embedding model, using the
///     <see cref="IEmbeddingGenerator{TInput,TEmbedding}" /> implementation that ships with OllamaSharp.
/// </summary>
/// <remarks>
///     The generator is created once and reused. Every failure path — unreachable endpoint, missing model,
///     provider error — is converted to <c>null</c> and logged, because a broken embedder must degrade to
///     "no whitelist match" rather than block an investigation.
/// </remarks>
public sealed class OllamaSignalEmbedder : ISignalEmbedder, IDisposable
{
    private readonly IEmbeddingGenerator<string, Embedding<float>> _generator;
    private readonly ILogger<OllamaSignalEmbedder> _logger;
    private readonly string _modelId;
    private readonly HttpClient _httpClient;
    private bool _disposed;





    /// <summary>
    ///     Initializes a new instance of the <see cref="OllamaSignalEmbedder" /> class.
    /// </summary>
    /// <param name="options">The whitelist options that name the embedding model and endpoint.</param>
    /// <param name="logger">The logger for embedding diagnostics.</param>
    public OllamaSignalEmbedder(IOptions<SignalWhitelistOptions> options, ILogger<OllamaSignalEmbedder> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        SignalWhitelistOptions settings = options.Value;
        _logger = logger;
        _modelId = string.IsNullOrWhiteSpace(settings.EmbeddingModelId) ? "nomic-embed-text" : settings.EmbeddingModelId;

        string endpoint = string.IsNullOrWhiteSpace(settings.EmbeddingEndpoint) ? "http://127.0.0.1:11434" : settings.EmbeddingEndpoint;

        _httpClient = new()
        {
                BaseAddress = new(endpoint),
                Timeout = TimeSpan.FromMinutes(2)
        };

        OllamaApiClient client = new(_httpClient, _modelId)
        {
                SelectedModel = _modelId
        };

        // OllamaApiClient implements IEmbeddingGenerator<string, Embedding<float>>; it is the only
        // capability this type needs, so the narrower interface is what gets retained.
        _generator = client;
    }





    /// <inheritdoc />
    public string ModelId => _modelId;





    /// <inheritdoc />
    public async Task<float[]?> TryEmbedAsync(string signalText, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(signalText))
        {
            return null;
        }

        try
        {
            ReadOnlyMemory<float> vector = await _generator.GenerateVectorAsync(signalText, cancellationToken: cancellationToken).ConfigureAwait(false);
            return vector.IsEmpty ? null : vector.ToArray();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Caller-initiated cancellation must propagate.
            throw;
        }
        catch (Exception ex)
        {
            // Fail open: no vector means no whitelist match, never a blocked signal.
            _logger.LogWarning(ex, "Signal embedding failed for model {ModelId}; treating signal as not whitelisted.", _modelId);
            return null;
        }
    }





    /// <summary>
    ///     Releases the HTTP transport used to reach the embedding endpoint.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _httpClient.Dispose();
    }

}
