// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         ModelCardSignalEmbedderTests.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using SentinelCore.Contracts;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Agents;
using SentinelCore.Orchestrations.Infrastructure.Embeddings;
using SentinelCore.Orchestrations.Infrastructure.Providers;





namespace SentinelCore.Tests;





/// <summary>
///     Verifies the signal embedder against the card authority: every outcome is either a vector the
///     platform dimension warrants, or a loud fail-open report with no exception to the caller.
/// </summary>
/// <remarks>
///     The embedder, resolver, health monitor, and settings are the live classes; the only fixture is the
///     provider HTTP boundary (<see cref="StubEmbeddingGeneratorFactory" />), except where build-time
///     refusals are the subject and the real <see cref="ModelProviderFactory" /> serves. Cancellation is
///     an exception to fail-open: caller-initiated cancellation must propagate.
/// </remarks>
[TestClass]
public sealed class ModelCardSignalEmbedderTests
{
    private static (SentinelCoreSettings Settings, ModelResolver Resolver) Resolver()
    {
        SentinelCoreSettings settings = new();
        return (settings, new ModelResolver(Options.Create(settings)));
    }





    private static ModelCardSignalEmbedder Embedder(ModelResolver resolver, IEmbeddingGeneratorFactory factory, EmbeddingCardHealthMonitor monitor)
    {
        return new ModelCardSignalEmbedder(resolver, factory, monitor, NullLogger<ModelCardSignalEmbedder>.Instance);
    }





    /// <summary>
    ///     Before any vector has been produced the embedder must not claim a model.
    /// </summary>
    [TestMethod]
    public void ModelId_BeforeFirstVector_IsEmpty()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelResolver resolver) = Resolver();
        StubEmbeddingGeneratorFactory factory = new(new StubEmbeddingGenerator(StubEmbeddingGenerator.StubBehaviour.ProduceVector));
        ModelCardSignalEmbedder embedder = Embedder(resolver, factory, new EmbeddingCardHealthMonitor(NullLogger<EmbeddingCardHealthMonitor>.Instance));

        // Act + Assert
        Assert.IsEmpty(embedder.ModelId, "A never-exercised embedder must not claim a model.");
    }





    /// <summary>
    ///     Whitespace text cannot be embedded and must not even reach the factory.
    /// </summary>
    [TestMethod]
    public async Task TryEmbedAsync_WhitespaceText_ReturnsNullWithoutBuildingGenerator()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelResolver resolver) = Resolver();
        settings.EmbeddingModel = TestModelCards.OllamaCard("mxbai-embed-large:latest");
        StubEmbeddingGeneratorFactory factory = new(new StubEmbeddingGenerator(StubEmbeddingGenerator.StubBehaviour.ProduceVector));
        ModelCardSignalEmbedder embedder = new(resolver, factory, new EmbeddingCardHealthMonitor(NullLogger<EmbeddingCardHealthMonitor>.Instance), NullLogger<ModelCardSignalEmbedder>.Instance);

        // Act
        float[]? vector = await embedder.TryEmbedAsync("   \r\n\t ").ConfigureAwait(false);

        // Assert
        Assert.IsNull(vector, "Whitespace text has nothing to vectorise.");
        Assert.AreEqual(0, factory.Builds, "The generator must not be built for text the embedder cannot use.");
    }





    /// <summary>
    ///     Without an embedding card the embedder fails open and reports the absence loudly.
    /// </summary>
    [TestMethod]
    public async Task TryEmbedAsync_NoEmbeddingCard_ReportsProblemAndReturnsNull()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelResolver resolver) = Resolver();
        EmbeddingCardHealthMonitor monitor = new(NullLogger<EmbeddingCardHealthMonitor>.Instance);
        ModelCardSignalEmbedder embedder = new(resolver, new StubEmbeddingGeneratorFactory(new StubEmbeddingGenerator(StubEmbeddingGenerator.StubBehaviour.ProduceVector)), monitor, NullLogger<ModelCardSignalEmbedder>.Instance);

        // Act
        float[]? vector = await embedder.TryEmbedAsync("a signal text").ConfigureAwait(false);

        // Assert
        Assert.IsNull(vector, "No card means no vector — fail open.");
        StringAssert.Contains(monitor.Problem, "No embedding card", "The absence must be named on the operator surface.");
        Assert.IsFalse(monitor.IsKnownHealthy);
    }





    /// <summary>
    ///     A card that names no model is an unconfigured card, reported not defaulted.
    /// </summary>
    [TestMethod]
    public async Task TryEmbedAsync_CardWithoutModelId_ReportsProblemAndReturnsNull()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelResolver resolver) = Resolver();
        settings.EmbeddingModel = TestModelCards.OllamaCard("mxbai-embed-large:latest");
        settings.EmbeddingModel.ModelId = "";
        EmbeddingCardHealthMonitor monitor = new(NullLogger<EmbeddingCardHealthMonitor>.Instance);
        ModelCardSignalEmbedder embedder = Embedder(resolver, new StubEmbeddingGeneratorFactory(new StubEmbeddingGenerator(StubEmbeddingGenerator.StubBehaviour.ProduceVector)), monitor);

        // Act
        float[]? vector = await embedder.TryEmbedAsync("a signal text").ConfigureAwait(false);

        // Assert
        Assert.IsNull(vector);
        StringAssert.Contains(monitor.Problem, "names no model", "An unnamed card must be reported as a gate condition.");
    }





    /// <summary>
    ///     A provider without embedding capability must be reported, and the real factory is the one
    ///     refusing — not a fixture.
    /// </summary>
    [TestMethod]
    public async Task TryEmbedAsync_UnsupportedProvider_ReportsProblemAndReturnsNull()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelResolver resolver) = Resolver();
        settings.EmbeddingModel = new ModelProfile(endpoint: "https://api.anthropic.com", modelId: "claude-test", temperature: 0.1f, provider: ModelProfile.ModelProvider.Anthropic, apiKey: "key", alias: "Embed");
        EmbeddingCardHealthMonitor monitor = new(NullLogger<EmbeddingCardHealthMonitor>.Instance);
        ModelCardSignalEmbedder embedder = new(resolver, new ModelProviderFactory(NullLoggerFactory.Instance), monitor, NullLogger<ModelCardSignalEmbedder>.Instance);

        // Act
        float[]? vector = await embedder.TryEmbedAsync("a signal text").ConfigureAwait(false);

        // Assert
        Assert.IsNull(vector, "No vector can come from a provider without the capability.");
        StringAssert.Contains(monitor.Problem, "embedding", "The refusal must name the capability.");
        Assert.IsFalse(monitor.IsKnownHealthy);
    }





    /// <summary>
    ///     A vector of the wrong width is never returned: the platform warrants exactly 1024 components.
    /// </summary>
    [TestMethod]
    public async Task TryEmbedAsync_WrongWidthVector_ReportsProblemAndReturnsNull()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelResolver resolver) = Resolver();
        settings.EmbeddingModel = TestModelCards.OllamaCard("mxbai-embed-large:latest");
        EmbeddingCardHealthMonitor monitor = new(NullLogger<EmbeddingCardHealthMonitor>.Instance);
        ModelCardSignalEmbedder embedder = new(resolver, new StubEmbeddingGeneratorFactory(new StubEmbeddingGenerator(StubEmbeddingGenerator.StubBehaviour.ProduceVector, vectorLength: 768)), monitor, NullLogger<ModelCardSignalEmbedder>.Instance);

        // Act
        float[]? vector = await embedder.TryEmbedAsync("a signal text").ConfigureAwait(false);

        // Assert
        Assert.IsNull(vector, "A 768-wide vector is not comparable in the platform's space and must be rejected.");
        StringAssert.Contains(monitor.Problem, "768", "The emitted width must be named.");
        StringAssert.Contains(monitor.Problem, EmbeddingDimensions.VectorDimension.ToString(), "The warranted width must be named.");
        Assert.IsFalse(monitor.IsKnownHealthy);
    }





    /// <summary>
    ///     An empty vector is no vector: fail open with a report, never an empty-width success.
    /// </summary>
    [TestMethod]
    public async Task TryEmbedAsync_EmptyVector_ReportsProblemAndReturnsNull()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelResolver resolver) = Resolver();
        settings.EmbeddingModel = TestModelCards.OllamaCard("mxbai-embed-large:latest");
        EmbeddingCardHealthMonitor monitor = new(NullLogger<EmbeddingCardHealthMonitor>.Instance);
        ModelCardSignalEmbedder embedder = new(resolver, new StubEmbeddingGeneratorFactory(new StubEmbeddingGenerator(StubEmbeddingGenerator.StubBehaviour.ProduceEmpty)), monitor, NullLogger<ModelCardSignalEmbedder>.Instance);

        // Act
        float[]? vector = await embedder.TryEmbedAsync("a signal text").ConfigureAwait(false);

        // Assert
        Assert.IsNull(vector);
        StringAssert.Contains(monitor.Problem, "empty vector", "The empty result must be named.");
        Assert.IsFalse(monitor.IsKnownHealthy);
    }





    /// <summary>
    ///     A provider fault is loud and open: no vector, a report, and no exception to the caller.
    /// </summary>
    [TestMethod]
    public async Task TryEmbedAsync_ProviderFault_ReportsProblemAndReturnsNull()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelResolver resolver) = Resolver();
        settings.EmbeddingModel = TestModelCards.OllamaCard("mxbai-embed-large:latest");
        EmbeddingCardHealthMonitor monitor = new(NullLogger<EmbeddingCardHealthMonitor>.Instance);
        ModelCardSignalEmbedder embedder = new(resolver, new StubEmbeddingGeneratorFactory(new StubEmbeddingGenerator(StubEmbeddingGenerator.StubBehaviour.Throw)), monitor, NullLogger<ModelCardSignalEmbedder>.Instance);

        // Act
        float[]? vector = await embedder.TryEmbedAsync("a signal text").ConfigureAwait(false);

        // Assert
        Assert.IsNull(vector, "A provider fault must degrade the card, not throw into the pipeline.");
        StringAssert.Contains(monitor.Problem, "failed to embed", "The fault must be attributed to the card.");
        Assert.IsFalse(monitor.IsKnownHealthy);
    }





    /// <summary>
    ///     Caller-initiated cancellation must propagate and must never be converted into a skip.
    /// </summary>
    [TestMethod]
    public async Task TryEmbedAsync_Cancellation_Propagates()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelResolver resolver) = Resolver();
        settings.EmbeddingModel = TestModelCards.OllamaCard("mxbai-embed-large:latest");
        StubEmbeddingGeneratorFactory factory = new(new StubEmbeddingGenerator(StubEmbeddingGenerator.StubBehaviour.ObserveCancellation));
        ModelCardSignalEmbedder embedder = new(resolver, factory, new EmbeddingCardHealthMonitor(NullLogger<EmbeddingCardHealthMonitor>.Instance), NullLogger<ModelCardSignalEmbedder>.Instance);
        CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        // Act
        async Task Act() => await embedder.TryEmbedAsync("a signal text", cancellation.Token).ConfigureAwait(false);

        // Assert
        OperationCanceledException cancellationException = await Assert.ThrowsExactlyAsync<OperationCanceledException>(Act).ConfigureAwait(false);
        Assert.AreEqual(cancellation.Token, cancellationException.CancellationToken, "The caller's cancellation token must reach the caller, not a card-defect report.");
        Assert.AreEqual(1, factory.Builds, "The generator was built before the call; the cancellation came from the generation boundary.");
    }





    /// <summary>
    ///     A vector at exactly the platform dimension flows through with its model named and the card
    ///     reported healthy.
    /// </summary>
    [TestMethod]
    public async Task TryEmbedAsync_CorrectWidth_ReturnsVectorAndReportsHealthy()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelResolver resolver) = Resolver();
        settings.EmbeddingModel = TestModelCards.OllamaCard("mxbai-embed-large:latest");
        EmbeddingCardHealthMonitor monitor = new(NullLogger<EmbeddingCardHealthMonitor>.Instance);
        ModelCardSignalEmbedder embedder = new(resolver, new StubEmbeddingGeneratorFactory(new StubEmbeddingGenerator(StubEmbeddingGenerator.StubBehaviour.ProduceVector)), monitor, NullLogger<ModelCardSignalEmbedder>.Instance);

        // Act
        float[]? vector = await embedder.TryEmbedAsync("a signal text").ConfigureAwait(false);

        // Assert
        Assert.IsNotNull(vector, "A warranted vector must flow through.");
        Assert.AreEqual(EmbeddingDimensions.VectorDimension, vector.Length, "The returned vector is stored, so it must carry the platform dimension.");
        Assert.IsTrue(monitor.IsKnownHealthy, "A passing vector is the card's validation.");
        Assert.AreEqual("mxbai-embed-large:latest", monitor.ModelId);
        Assert.IsNull(monitor.Problem);
        Assert.AreEqual("mxbai-embed-large:latest", embedder.ModelId, "The embedder must expose the model so persistence can tag comparability.");
    }





    /// <summary>
    ///     An edited card is picked up on the next attempt: the generator is rebuilt against the new card.
    /// </summary>
    [TestMethod]
    public async Task TryEmbedAsync_EditedCard_RebuildsGenerator()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelResolver resolver) = Resolver();
        settings.EmbeddingModel = TestModelCards.OllamaCard("first-embed:latest");
        StubEmbeddingGeneratorFactory factory = new(new StubEmbeddingGenerator(StubEmbeddingGenerator.StubBehaviour.ProduceVector));
        EmbeddingCardHealthMonitor monitor = new(NullLogger<EmbeddingCardHealthMonitor>.Instance);
        ModelCardSignalEmbedder embedder = new(resolver, factory, monitor, NullLogger<ModelCardSignalEmbedder>.Instance);

        // Act
        float[]? firstVector = await embedder.TryEmbedAsync("a signal text").ConfigureAwait(false);
        settings.EmbeddingModel = TestModelCards.OllamaCard("second-embed:latest");
        float[]? secondVector = await embedder.TryEmbedAsync("another signal text").ConfigureAwait(false);

        // Assert
        Assert.IsNotNull(firstVector);
        Assert.IsNotNull(secondVector);
        Assert.AreEqual(2, factory.Builds, "A changed card must rebuild its generator: an edit is a decision, not a cache miss to ignore.");
    }





    /// <summary>
    ///     The same card does not rebuild: identity caching is observable behaviour, not an implementation
    ///     detail, because it pins transport and model reuse.
    /// </summary>
    [TestMethod]
    public async Task TryEmbedAsync_SameCardTwice_BuildsOnce()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelResolver resolver) = Resolver();
        settings.EmbeddingModel = TestModelCards.OllamaCard("mxbai-embed-large:latest");
        StubEmbeddingGeneratorFactory factory = new(new StubEmbeddingGenerator(StubEmbeddingGenerator.StubBehaviour.ProduceVector));
        ModelCardSignalEmbedder embedder = new(resolver, factory, new EmbeddingCardHealthMonitor(NullLogger<EmbeddingCardHealthMonitor>.Instance), NullLogger<ModelCardSignalEmbedder>.Instance);

        // Act
        await embedder.TryEmbedAsync("first").ConfigureAwait(false);
        await embedder.TryEmbedAsync("second").ConfigureAwait(false);

        // Assert
        Assert.AreEqual(1, factory.Builds, "An unchanged card must reuse its generator and the factory transport it carries.");
    }
}
