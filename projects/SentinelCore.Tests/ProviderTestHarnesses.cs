// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         ProviderTestHarnesses.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using Microsoft.Extensions.AI;

using SentinelCore.Contracts;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Agents;
using SentinelCore.Orchestrations.Agents.AgentPresets;





namespace SentinelCore.Tests;





/// <summary>
///     The one external boundary the provider tests control: a deterministic embedding generator standing
///     in for a live model host.
/// </summary>
/// <remarks>
///     Nothing SentinelCore owns is faked anywhere in these tests. This class implements Microsoft's
///     <see cref="IEmbeddingGenerator{string, Embedding{float}}" /> abstraction only — the provider HTTP
///     boundary — so vector outcomes (width, emptiness, faults, cancellation) are deterministic without a
///     live inference endpoint. Every SentinelCore class is the real, live implementation.
/// </remarks>
public sealed class StubEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
{
    /// <summary>
    ///     What the stub does when asked for a vector.
    /// </summary>
    public enum StubBehaviour
    {
        /// <summary>Produce a vector of the configured width.</summary>
        ProduceVector,

        /// <summary>Produce an empty vector.</summary>
        ProduceEmpty,

        /// <summary>Throw an exception, as an unreachable or failing host does.</summary>
        Throw,

        /// <summary>Honour cancellation before producing, as a real call does.</summary>
        ObserveCancellation
    }

    private readonly Action<int>? _onCall;
    private readonly StubBehaviour _behaviour;
    private readonly int _vectorLength;
    private int _calls;





    /// <summary>
    ///     Initializes the stub with the behaviour every call exhibits.
    /// </summary>
    /// <param name="behaviour">The behaviour of every generation call.</param>
    /// <param name="vectorLength">The vector width produced, defaulting to the platform dimension.</param>
    /// <param name="onCall">
    ///     Optional hook invoked before each generation with the 1-based call index, so a scenario can
    ///     change the world at an exact boundary — for example cancelling between the first record's save
    ///     and the second record's embedding.
    /// </param>
    public StubEmbeddingGenerator(StubBehaviour behaviour, int vectorLength = EmbeddingDimensions.VectorDimension, Action<int>? onCall = null)
    {
        _behaviour = behaviour;
        _vectorLength = vectorLength;
        _onCall = onCall;
    }





    /// <summary>
    ///     How many generation calls the stub has served.
    /// </summary>
    public int Calls => _calls;





    /// <summary>
    ///     Runs the configured per-call hook, then produces one vector per input according to the stub's
    ///     configured behaviour, and returns them as <see cref="GeneratedEmbeddings{Embedding{float}}" />.
    /// </summary>
    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default)
    {
        int callIndex = Interlocked.Increment(ref _calls);
        _onCall?.Invoke(callIndex);

        List<Embedding<float>> embeddings = [];
        foreach (string value in values)
        {
            embeddings.Add(new Embedding<float>(Produce(value, cancellationToken)));
        }

        return Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(embeddings));
    }





    /// <summary>The stub exposes no optional services.</summary>
    public object? GetService(Type serviceType, object? serviceKey = null) => null;





    /// <summary>Nothing to release; the stub owns no resources.</summary>
    public void Dispose()
    {
    }





    private ReadOnlyMemory<float> Produce(string value, CancellationToken cancellationToken)
    {
        return _behaviour switch
        {
                StubBehaviour.ProduceEmpty => ReadOnlyMemory<float>.Empty,
                StubBehaviour.Throw => throw new InvalidOperationException($"Stub embedding failure for '{value}'."),
                StubBehaviour.ObserveCancellation => ObserveAndProduce(value, cancellationToken),
                _ => Vector()
        };
    }





    private ReadOnlyMemory<float> ObserveAndProduce(string value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Vector();
    }





    private float[] Vector()
    {
        float[] vector = new float[_vectorLength];
        Array.Fill(vector, 0.5f);
        return vector;
    }
}






/// <summary>
///     Factory fixture on the platform's embedding-generator seam: hands out one deterministic stub
///     regardless of the card, and counts builds so card-identity rebuilds are observable.
/// </summary>
/// <remarks>
///     The seam is the live <see cref="IEmbeddingGeneratorFactory" /> contract; the real
///     <c>ModelProviderFactory</c> takes its place in the tests that exercise build-time capability
///     refusals, which need no stub.
/// </remarks>
public sealed class StubEmbeddingGeneratorFactory(IEmbeddingGenerator<string, Embedding<float>> generator) : IEmbeddingGeneratorFactory
{
    private int _builds;





    /// <summary>
    ///     How many times the factory has built a generator.
    /// </summary>
    public int Builds => _builds;





    /// <summary>Counts the build request and returns the single deterministic stub, regardless of the card.</summary>
    /// <param name="model">The model card; not inspected by the stub.</param>
    /// <returns>The prebuilt stub generator.</returns>
    public IEmbeddingGenerator<string, Embedding<float>> CreateEmbeddingGenerator(ModelProfile model)
    {
        Interlocked.Increment(ref _builds);
        return generator;
    }
}






/// <summary>
///     Card and settings builders shared by the model-card test classes.
/// </summary>
public static class TestModelCards
{
    /// <summary>
    ///     Builds a complete Ollama card.
    /// </summary>
    /// <param name="modelId">The model identifier the card names.</param>
    /// <param name="endpoint">The endpoint, defaulting to the local Ollama host.</param>
    /// <returns>The card.</returns>
    public static ModelProfile OllamaCard(string modelId, string endpoint = "http://127.0.0.1:11434")
    {
        return new(endpoint: endpoint, modelId: modelId, temperature: 0.1f, provider: ModelProfile.ModelProvider.Ollama, alias: modelId);
    }





    /// <summary>
    ///     Binds a card under every alias the live preset catalog resolves through.
    /// </summary>
    /// <param name="settings">The settings whose card dictionary is filled.</param>
    /// <remarks>
    ///     The binding keys come from the catalog itself, so the test never re-states them: if the catalog
    ///     grows or renames a binding, the test follows instead of drift.
    /// </remarks>
    public static void BindEveryPreset(SentinelCoreSettings settings)
    {
        foreach (AgentPreset preset in Enum.GetValues<AgentPreset>())
        {
            AgentPresetDefinition definition = AgentPresetDefinition.FromName(preset);
            string bindingKey = definition.ModelCardAlias ?? definition.AgentName;
            settings.ModelCards[bindingKey] = OllamaCard(bindingKey + "-model");
        }
    }





    /// <summary>
    ///     Returns every binding alias the live preset catalog resolves through.
    /// </summary>
    /// <param name="settings">Unused; present so the call reads as part of the settings surface.</param>
    /// <returns>The binding aliases, deduplicated, in catalog order.</returns>
    public static IReadOnlyList<string> CatalogBindingKeys(SentinelCoreSettings settings)
    {
        List<string> keys = [];

        foreach (AgentPreset preset in Enum.GetValues<AgentPreset>())
        {
            AgentPresetDefinition definition = AgentPresetDefinition.FromName(preset);
            string bindingKey = definition.ModelCardAlias ?? definition.AgentName;

            if (!keys.Contains(bindingKey, StringComparer.OrdinalIgnoreCase))
            {
                keys.Add(bindingKey);
            }
        }

        return keys;
    }
}
