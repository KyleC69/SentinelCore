// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         SignalEmbeddingBackfillServiceTests.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using Microsoft.Data.SqlTypes;

using SentinelCore.CaseFlowEngine.DBEntities;
using SentinelCore.CaseFlowEngine.DBEntities.Data.Entities;
using SentinelCore.CaseFlowEngine.Persistence;
using SentinelCore.Contracts;
using SentinelCore.Contracts.CaseFlow;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Agents;
using SentinelCore.Orchestrations.Infrastructure;
using SentinelCore.Orchestrations.Infrastructure.Embeddings;
using SentinelCore.Orchestrations.Infrastructure.Providers;





namespace SentinelCore.Tests;





/// <summary>
///     Verifies the backfill end to end: the live service over the live repository, the live embedder, the
///     live resolver, and a real LocalDB database — only the model host is deterministic.
/// </summary>
/// <remarks>
///     The report's counts are outcome accounting the operator reads: scanned, generated, skipped. Every
///     count must reflect reality, including the mid-run cancellation, which stops the run and leaves
///     exactly the already-processed records embedded.
/// </remarks>
[TestClass]
[DoNotParallelize]
public sealed class SignalEmbeddingBackfillServiceTests
{
    private static IDbContextFactory<SentinelCoreDBContext> Factory = null!;





    [ClassInitialize]
    public static async Task ClassInitializeAsync(TestContext context)
    {
        await TestSignalDatabase.InitializeAsync().ConfigureAwait(false);
        Factory = TestSignalDatabase.Factory ?? throw new InvalidOperationException("The test database did not initialize; tests report themselves inconclusive.");
    }





    [TestInitialize]
    public async Task ClearBetweenTests()
    {
        await TestSignalDatabase.ClearSignalsAsync().ConfigureAwait(false);
    }





    private static void EnsureRunnable()
    {
        if (TestSignalDatabase.EnvironmentFault is not null)
        {
            Assert.Inconclusive($"LocalDB cannot express the schema (environment capability, not platform code): {TestSignalDatabase.EnvironmentFault.Message}");
        }
    }





    /// <summary>
    ///     Builds the live chain: backfill service + repository + card embedder + resolver + health, with the
    ///     single fixture at the model-host boundary.
    /// </summary>
    private static (SignalEmbeddingBackfillService Service, StubEmbeddingGeneratorFactory Host, EmbeddingCardHealthMonitor Monitor) Chain(StubEmbeddingGenerator.StubBehaviour behaviour, int vectorLength = EmbeddingDimensions.VectorDimension, Action<int>? onCall = null)
    {
        IDbContextFactory<SentinelCoreDBContext> factory = Factory;
        SentinelCoreSettings settings = new();
        settings.EmbeddingModel = TestModelCards.OllamaCard("stub-embed:latest");
        ModelResolver resolver = new(Microsoft.Extensions.Options.Options.Create(settings));
        StubEmbeddingGeneratorFactory host = new(new StubEmbeddingGenerator(behaviour, vectorLength, onCall));
        EmbeddingCardHealthMonitor monitor = new(NullLogger<EmbeddingCardHealthMonitor>.Instance);
        ModelCardSignalEmbedder embedder = new(resolver, host, monitor, NullLogger<ModelCardSignalEmbedder>.Instance);
        SignalEmbeddingBackfillService service = new(new SignalRepository(factory), embedder, NullLogger<SignalEmbeddingBackfillService>.Instance);
        return (service, host, monitor);
    }





    /// <summary>
    ///     An empty database is no work at all.
    /// </summary>
    [TestMethod]
    public async Task BackfillSignalEmbeddingsAsync_EmptyDatabase_ZeroReport()
    {
        // Arrange
        EnsureRunnable();
        (SignalEmbeddingBackfillService service, _, _) = Chain(StubEmbeddingGenerator.StubBehaviour.ProduceVector);

        // Act
        SignalEmbeddingBackfillReport report = await service.BackfillSignalEmbeddingsAsync().ConfigureAwait(false);

        // Assert
        Assert.AreEqual(0, report.Scanned);
        Assert.AreEqual(0, report.Generated);
        Assert.AreEqual(0, report.Skipped);
    }





    /// <summary>
    ///     A non-positive bound processes nothing and reports it honestly.
    /// </summary>
    [TestMethod]
    public async Task BackfillSignalEmbeddingsAsync_NonPositiveMax_ReportsNothing()
    {
        // Arrange
        EnsureRunnable();
        (SignalEmbeddingBackfillService service, _, _) = Chain(StubEmbeddingGenerator.StubBehaviour.ProduceVector);

        // Act
        SignalEmbeddingBackfillReport report = await service.BackfillSignalEmbeddingsAsync(maxResults: 0).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(0, report.Scanned, "A zero-bounded run must not read the work queue.");
    }





    /// <summary>
    ///     Missing embeddings are generated, persisted, and counted, with the model named for comparability.
    /// </summary>
    [TestMethod]
    public async Task BackfillSignalEmbeddingsAsync_PersistsVectorsForMissingEmbeddings()
    {
        // Arrange
        EnsureRunnable();
        (SignalEmbeddingBackfillService service, _, _) = Chain(StubEmbeddingGenerator.StubBehaviour.ProduceVector);
        _ = await TestSignalDatabase.SeedSignalAsync("first").ConfigureAwait(false);
        _ = await TestSignalDatabase.SeedSignalAsync("second").ConfigureAwait(false);
        _ = await TestSignalDatabase.SeedSignalAsync("third").ConfigureAwait(false);

        // Act
        SignalEmbeddingBackfillReport report = await service.BackfillSignalEmbeddingsAsync().ConfigureAwait(false);

        // Assert
        Assert.AreEqual(3, report.Scanned, "Every record that lacked a vector was offered to the run.");
        Assert.AreEqual(3, report.Generated, "The run must account for every vector it persisted.");
        Assert.AreEqual(0, report.Skipped);
        Assert.AreEqual("stub-embed:latest", report.EmbeddingModelId, "The report names the model so the operator can judge comparability.");

        await using SentinelCoreDBContext verify = await Factory.CreateDbContextAsync().ConfigureAwait(false);
        List<SignalEntity> rows = await verify.SignalEntities.AsNoTracking().ToListAsync().ConfigureAwait(false);
        Assert.IsTrue(rows.All(row => row.Embedding is not null && row.Embedding.Value.Memory.Length == EmbeddingDimensions.VectorDimension), "Every processed record must carry the platform dimension.");
    }





    /// <summary>
    ///     Already-embedded records are invisible to the run: the backfill never touches them.
    /// </summary>
    [TestMethod]
    public async Task BackfillSignalEmbeddingsAsync_LeavesEmbeddedRowsAlone()
    {
        // Arrange
        EnsureRunnable();
        (SignalEmbeddingBackfillService service, _, _) = Chain(StubEmbeddingGenerator.StubBehaviour.ProduceVector);
        _ = await TestSignalDatabase.SeedSignalAsync("embedded already", embedding: new float[EmbeddingDimensions.VectorDimension].ToSqlVector()).ConfigureAwait(false);
        _ = await TestSignalDatabase.SeedSignalAsync("missing one").ConfigureAwait(false);
        _ = await TestSignalDatabase.SeedSignalAsync("missing two").ConfigureAwait(false);

        // Act
        SignalEmbeddingBackfillReport report = await service.BackfillSignalEmbeddingsAsync().ConfigureAwait(false);

        // Assert
        Assert.AreEqual(2, report.Scanned, "The embedded record must not be offered for embedding again.");
        Assert.AreEqual(2, report.Generated);
    }





    /// <summary>
    ///     A failing model host is loud and open: every record is skipped and counted, and the run completes.
    /// </summary>
    [TestMethod]
    public async Task BackfillSignalEmbeddingsAsync_ProviderFault_SkipsAllAndCompletes()
    {
        // Arrange
        EnsureRunnable();
        (SignalEmbeddingBackfillService service, StubEmbeddingGeneratorFactory host, EmbeddingCardHealthMonitor monitor) = Chain(StubEmbeddingGenerator.StubBehaviour.Throw);
        _ = await TestSignalDatabase.SeedSignalAsync("one").ConfigureAwait(false);
        _ = await TestSignalDatabase.SeedSignalAsync("two").ConfigureAwait(false);
        _ = await TestSignalDatabase.SeedSignalAsync("three").ConfigureAwait(false);

        // Act
        SignalEmbeddingBackfillReport report = await service.BackfillSignalEmbeddingsAsync().ConfigureAwait(false);

        // Assert
        Assert.AreEqual(3, report.Scanned);
        Assert.AreEqual(0, report.Generated, "No vector came out of a failing host.");
        Assert.AreEqual(3, report.Skipped, "The run must account for every record it left untouched.");
        Assert.AreEqual(1, host.Builds, "The fault is the host's, not the card's: the generator is built once and reused.");
        StringAssert.Contains(monitor.Problem, "failed to embed", "The health surface must carry the reason.");

        await using SentinelCoreDBContext verify = await Factory.CreateDbContextAsync().ConfigureAwait(false);
        List<SignalEntity> rows = await verify.SignalEntities.AsNoTracking().ToListAsync().ConfigureAwait(false);
        Assert.IsTrue(rows.All(row => row.Embedding is null), "Skipped records keep their empty Embedding column for the next run.");
    }





    /// <summary>
    ///     Wrong-width vectors are skipped and counted: a misconfigured card degrades, silently saving
    ///     nothing, loudly saying everything.
    /// </summary>
    [TestMethod]
    public async Task BackfillSignalEmbeddingsAsync_WrongWidthVectors_SkipsAll()
    {
        // Arrange
        EnsureRunnable();
        (SignalEmbeddingBackfillService service, _, EmbeddingCardHealthMonitor monitor) = Chain(StubEmbeddingGenerator.StubBehaviour.ProduceVector, vectorLength: 768);
        _ = await TestSignalDatabase.SeedSignalAsync("one").ConfigureAwait(false);
        _ = await TestSignalDatabase.SeedSignalAsync("two").ConfigureAwait(false);

        // Act
        SignalEmbeddingBackfillReport report = await service.BackfillSignalEmbeddingsAsync().ConfigureAwait(false);

        // Assert
        Assert.AreEqual(2, report.Skipped);
        Assert.AreEqual(0, report.Generated);
        StringAssert.Contains(monitor.Problem, "768", "The card is unhealthy after the first rejection.");

        await using SentinelCoreDBContext verify = await Factory.CreateDbContextAsync().ConfigureAwait(false);
        List<SignalEntity> rows = await verify.SignalEntities.AsNoTracking().ToListAsync().ConfigureAwait(false);
        Assert.IsTrue(rows.All(row => row.Embedding is null), "Nothing outside the platform dimension is ever stored.");
    }





    /// <summary>
    ///     Cancellation stops the run between records: what was done stays done, the rest stays untouched,
    ///     and the cancellation reaches the caller as control flow.
    /// </summary>
    [TestMethod]
    public async Task BackfillSignalEmbeddingsAsync_CancelledMidRun_PropagatesAndKeepsProgress()
    {
        // Arrange
        EnsureRunnable();
        CancellationTokenSource cancellation = new();
        (SignalEmbeddingBackfillService service, _, _) = Chain(StubEmbeddingGenerator.StubBehaviour.ObserveCancellation, onCall: callIndex =>
        {
            // Cancel at the boundary between the first record (produced and saved) and the second
            // record's embedding attempt: the second call must see the cancelled token.
            if (callIndex == 2)
            {
                cancellation.Cancel();
            }
        });
        int firstId = await TestSignalDatabase.SeedSignalAsync("first").ConfigureAwait(false);
        _ = await TestSignalDatabase.SeedSignalAsync("second").ConfigureAwait(false);
        _ = await TestSignalDatabase.SeedSignalAsync("third").ConfigureAwait(false);

        // Act
        OperationCanceledException? cancelled = null;
        try
        {
            await service.BackfillSignalEmbeddingsAsync(cancellationToken: cancellation.Token).ConfigureAwait(false);
            Assert.Fail("The run must surface the cancellation as control flow.");
        }
        catch (OperationCanceledException caught)
        {
            // TaskCanceledException derives from OperationCanceledException: the save pipeline surfaces the
            // token cancellation through it, and both are the same contract.
            cancelled = caught;
        }

        // Assert
        Assert.IsNotNull(cancelled, "The cancellation must reach the caller, never be converted into a skip.");
        Assert.IsTrue(cancelled.CancellationToken.IsCancellationRequested, "The propagated exception carries a token derived from the caller's cancellation.");

        await using SentinelCoreDBContext verify = await Factory.CreateDbContextAsync().ConfigureAwait(false);
        var firstRow = await verify.SignalEntities.AsNoTracking().FirstAsync(row => row.Id == firstId).ConfigureAwait(false);
        Assert.IsNotNull(firstRow.Embedding, "Completed work survives the cancellation: the first record kept its vector.");
        List<SignalEntity> remaining = await verify.SignalEntities.AsNoTracking().Where(row => row.Id != firstId).ToListAsync().ConfigureAwait(false);
        Assert.IsTrue(remaining.All(row => row.Embedding is null), "Records the cancelled run never reached must be untouched.");
    }





    /// <summary>
    ///     A bounded run cannot sweep the whole table: the bound is the operator's cost control.
    /// </summary>
    [TestMethod]
    public async Task BackfillSignalEmbeddingsAsync_RespectsMaxResults()
    {
        // Arrange
        EnsureRunnable();
        (SignalEmbeddingBackfillService service, _, _) = Chain(StubEmbeddingGenerator.StubBehaviour.ProduceVector);
        _ = await TestSignalDatabase.SeedSignalAsync("one").ConfigureAwait(false);
        _ = await TestSignalDatabase.SeedSignalAsync("two").ConfigureAwait(false);
        _ = await TestSignalDatabase.SeedSignalAsync("three").ConfigureAwait(false);
        _ = await TestSignalDatabase.SeedSignalAsync("four").ConfigureAwait(false);

        // Act
        SignalEmbeddingBackfillReport report = await service.BackfillSignalEmbeddingsAsync(maxResults: 2).ConfigureAwait(false);

        // Assert
        Assert.AreEqual(2, report.Scanned);
        Assert.AreEqual(2, report.Generated, "A bounded run embeds exactly its bound.");
    }
}
