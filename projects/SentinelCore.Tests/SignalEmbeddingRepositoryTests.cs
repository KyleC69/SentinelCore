// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         SignalEmbeddingRepositoryTests.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using Microsoft.EntityFrameworkCore;

using Microsoft.Data.SqlTypes;

using SentinelCore.Contracts;
using SentinelCore.CaseFlowEngine.DBEntities;
using SentinelCore.CaseFlowEngine.Persistence;





namespace SentinelCore.Tests;





/// <summary>
///     Verifies the signal-repository operations the embedding capability depends on, against a real
///     LocalDB case-flow database brought to shape by the live schema initializer.
/// </summary>
/// <remarks>
///     The SQL Server vector columns, the sequence defaults, and the real EF mappings are under test: an
///     in-memory stand-in would prove nothing about the thing being stored. The write boundary is the
///     last line of the dimension contract: nothing is ever persisted outside the platform dimension.
/// </remarks>
[TestClass]
[DoNotParallelize]
public sealed class SignalEmbeddingRepositoryTests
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





    /// <summary>
    ///     Reports the environment fault when LocalDB cannot express the vector type: not a code failure.
    /// </summary>
    private static void EnsureRunnable()
    {
        if (TestSignalDatabase.EnvironmentFault is not null)
        {
            Assert.Inconclusive($"LocalDB cannot express the schema (environment capability, not platform code): {TestSignalDatabase.EnvironmentFault.Message}");
        }
    }





    /// <summary>
    ///     The vector width stored by every embedding column is not a tunable: it is the contract the nine
    ///     vector(1024) columns and every comparable space depend on.
    /// </summary>
    [TestMethod]
    public void PlatformDimension_IsPinnedToSchemaContract()
    {
        // Act + Assert
        Assert.AreEqual(1024, EmbeddingDimensions.VectorDimension, "The dimension is a storage-schema contract shared by signals, whitelist, pattern memory, and knowledge: drift here is silent and catastrophic.");
    }





    /// <summary>
    ///     An empty table lists nothing.
    /// </summary>
    [TestMethod]
    public async Task ListSignalsMissingEmbeddingAsync_EmptyDatabase_ReturnsEmpty()
    {
        // Arrange
        EnsureRunnable();
        SignalRepository repository = new(Factory);

        // Act
        IReadOnlyList<Contracts.CaseFlow.Signal> pending = await repository.ListSignalsMissingEmbeddingAsync().ConfigureAwait(false);

        // Assert
        Assert.IsEmpty(pending);
    }





    /// <summary>
    ///     Only rows without an embedding are listed; embedded rows are invisible to the backfill.
    /// </summary>
    [TestMethod]
    public async Task ListSignalsMissingEmbeddingAsync_ReturnsOnlyRowsWithoutEmbedding()
    {
        // Arrange
        EnsureRunnable();
        SignalRepository repository = new(Factory);
        _ = await TestSignalDatabase.SeedSignalAsync("first missing").ConfigureAwait(false);
        int embeddedId = await TestSignalDatabase.SeedSignalAsync("already embedded", embedding: Embedding().ToSqlVector()).ConfigureAwait(false);
        _ = await TestSignalDatabase.SeedSignalAsync("second missing").ConfigureAwait(false);

        // Act
        IReadOnlyList<Contracts.CaseFlow.Signal> pending = await repository.ListSignalsMissingEmbeddingAsync().ConfigureAwait(false);

        // Assert
        Assert.HasCount(2, pending, "The embedded row must not queue for backfill.");
        Assert.IsFalse(pending.Any(signal => signal.Id == embeddedId), "An already-embedded row must not be listed again.");
        Assert.IsTrue(pending.All(signal => signal.SignalText.Length > 0));
    }





    /// <summary>
    ///     The work queue starts with the oldest signal and then the record id: a backfill repairs history
    ///     in recorded order.
    /// </summary>
    [TestMethod]
    public async Task ListSignalsMissingEmbeddingAsync_OrdersOldestFirst()
    {
        // Arrange
        EnsureRunnable();
        SignalRepository repository = new(Factory);
        DateTime baseTime = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        int newest = await TestSignalDatabase.SeedSignalAsync("newest", baseTime.AddHours(-1)).ConfigureAwait(false);
        int oldest = await TestSignalDatabase.SeedSignalAsync("oldest", baseTime.AddDays(-2)).ConfigureAwait(false);
        int middle = await TestSignalDatabase.SeedSignalAsync("middle", baseTime.AddDays(-1)).ConfigureAwait(false);

        // Act
        IReadOnlyList<Contracts.CaseFlow.Signal> pending = await repository.ListSignalsMissingEmbeddingAsync().ConfigureAwait(false);

        // Assert
        CollectionAssert.AreEqual(new[] { oldest, middle, newest }, pending.Select(signal => signal.Id).ToArray(), "The queue must run oldest recorded first.");
    }





    /// <summary>
    ///     The list honours its bound so a bounded run cannot balloon.
    /// </summary>
    [TestMethod]
    public async Task ListSignalsMissingEmbeddingAsync_RespectsMaxResults()
    {
        // Arrange
        EnsureRunnable();
        SignalRepository repository = new(Factory);
        _ = await TestSignalDatabase.SeedSignalAsync("one").ConfigureAwait(false);
        _ = await TestSignalDatabase.SeedSignalAsync("two").ConfigureAwait(false);
        _ = await TestSignalDatabase.SeedSignalAsync("three").ConfigureAwait(false);

        // Act
        IReadOnlyList<Contracts.CaseFlow.Signal> pending = await repository.ListSignalsMissingEmbeddingAsync(maxResults: 2).ConfigureAwait(false);

        // Assert
        Assert.HasCount(2, pending, "The bound must be honoured exactly.");
    }





    /// <summary>
    ///     A non-positive bound asks for nothing and must be answered with nothing, not with everything.
    /// </summary>
    [TestMethod]
    public async Task ListSignalsMissingEmbeddingAsync_NonPositiveMax_ReturnsEmpty()
    {
        // Arrange
        EnsureRunnable();
        SignalRepository repository = new(Factory);
        _ = await TestSignalDatabase.SeedSignalAsync("one").ConfigureAwait(false);

        // Act
        IReadOnlyList<Contracts.CaseFlow.Signal> zero = await repository.ListSignalsMissingEmbeddingAsync(maxResults: 0).ConfigureAwait(false);
        IReadOnlyList<Contracts.CaseFlow.Signal> negative = await repository.ListSignalsMissingEmbeddingAsync(maxResults: -1).ConfigureAwait(false);

        // Assert
        Assert.IsEmpty(zero, "A bounded run of zero must not read the table.");
        Assert.IsEmpty(negative);
    }





    /// <summary>
    ///     Whitespace-only text can never produce a vector: such rows would queue forever and must be
    ///     excluded at the source.
    /// </summary>
    [TestMethod]
    public async Task ListSignalsMissingEmbeddingAsync_ExcludesWhitespaceOnlyText()
    {
        // Arrange
        EnsureRunnable();
        SignalRepository repository = new(Factory);
        _ = await TestSignalDatabase.SeedSignalAsync("embeddable text").ConfigureAwait(false);
        _ = await TestSignalDatabase.SeedSignalAsync("   \t\r\n ").ConfigureAwait(false);

        // Act
        IReadOnlyList<Contracts.CaseFlow.Signal> pending = await repository.ListSignalsMissingEmbeddingAsync().ConfigureAwait(false);

        // Assert
        Assert.HasCount(1, pending, "Whitespace-only rows are permanently unembeddable, not missing work.");
        Assert.AreEqual("embeddable text", pending[0].SignalText);
    }





    /// <summary>
    ///     A warranted vector persists to the record and re-reads with the exact same components.
    /// </summary>
    [TestMethod]
    public async Task SaveSignalEmbeddingAsync_CorrectWidth_PersistsVector()
    {
        // Arrange
        EnsureRunnable();
        SignalRepository repository = new(Factory);
        int id = await TestSignalDatabase.SeedSignalAsync("to embed").ConfigureAwait(false);
        float[] embedding = Embedding();

        // Act
        bool saved = await repository.SaveSignalEmbeddingAsync(id, embedding).ConfigureAwait(false);

        // Assert
        Assert.IsTrue(saved, "A warranted vector must persist.");
        await using SentinelCoreDBContext verify = await Factory.CreateDbContextAsync().ConfigureAwait(false);
        var stored = await verify.SignalEntities.AsNoTracking().FirstAsync(entity => entity.Id == id).ConfigureAwait(false);
        Assert.IsNotNull(stored.Embedding, "The record must carry the vector after the save.");
        CollectionAssert.AreEqual(embedding, stored.Embedding.Value.Memory.ToArray(), "The stored components must be the ones that were written, bit for bit.");
    }





    /// <summary>
    ///     The write boundary refuses any vector outside the platform dimension: nothing outside the
    ///     comparable space is ever stored.
    /// </summary>
    [TestMethod]
    public async Task SaveSignalEmbeddingAsync_WrongWidth_IsRejected()
    {
        // Arrange
        EnsureRunnable();
        SignalRepository repository = new(Factory);
        int id = await TestSignalDatabase.SeedSignalAsync("wrong width").ConfigureAwait(false);

        // Act
        bool saved = await repository.SaveSignalEmbeddingAsync(id, Embedding(width: 768)).ConfigureAwait(false);

        // Assert
        Assert.IsFalse(saved, "A 768-wide vector must never reach a vector(1024) column.");
        await using SentinelCoreDBContext verify = await Factory.CreateDbContextAsync().ConfigureAwait(false);
        var stored = await verify.SignalEntities.AsNoTracking().FirstAsync(entity => entity.Id == id).ConfigureAwait(false);
        Assert.IsNull(stored.Embedding, "The rejection must leave the record untouched, so the row can be retried with a corrected card.");
    }





    /// <summary>
    ///     The save is idempotent and race-safe: a record that already carries a vector is never
    ///     overwritten with a second one.
    /// </summary>
    [TestMethod]
    public async Task SaveSignalEmbeddingAsync_AlreadyEmbedded_SecondSaveReturnsFalse()
    {
        // Arrange
        EnsureRunnable();
        SignalRepository repository = new(Factory);
        int id = await TestSignalDatabase.SeedSignalAsync("race").ConfigureAwait(false);
        float[] first = Embedding();
        float[] second = Embedding(width: EmbeddingDimensions.VectorDimension, seed: 2f);

        // Act
        bool firstSave = await repository.SaveSignalEmbeddingAsync(id, first).ConfigureAwait(false);
        bool secondSave = await repository.SaveSignalEmbeddingAsync(id, second).ConfigureAwait(false);

        // Assert
        Assert.IsTrue(firstSave);
        Assert.IsFalse(secondSave, "A concurrent writer wins: the second vector must not replace the first.");
        await using SentinelCoreDBContext verify = await Factory.CreateDbContextAsync().ConfigureAwait(false);
        var stored = await verify.SignalEntities.AsNoTracking().FirstAsync(entity => entity.Id == id).ConfigureAwait(false);
        CollectionAssert.AreEqual(first, stored.Embedding!.Value.Memory.ToArray(), "The record keeps exactly the vector that won.");
    }





    /// <summary>
    ///     An unknown record id reports false instead of throwing: the run treats it as a skip.
    /// </summary>
    [TestMethod]
    public async Task SaveSignalEmbeddingAsync_UnknownId_ReturnsFalse()
    {
        // Arrange
        EnsureRunnable();
        SignalRepository repository = new(Factory);

        // Act
        bool saved = await repository.SaveSignalEmbeddingAsync(signalEntityId: 987654, Embedding()).ConfigureAwait(false);

        // Assert
        Assert.IsFalse(saved);
    }





    /// <summary>
    ///     An empty vector is no vector, even inside the write boundary.
    /// </summary>
    [TestMethod]
    public async Task SaveSignalEmbeddingAsync_EmptyVector_ReturnsFalse()
    {
        // Arrange
        EnsureRunnable();
        SignalRepository repository = new(Factory);
        int id = await TestSignalDatabase.SeedSignalAsync("empty").ConfigureAwait(false);

        // Act
        bool saved = await repository.SaveSignalEmbeddingAsync(id, []).ConfigureAwait(false);

        // Assert
        Assert.IsFalse(saved);
    }





    private static float[] Embedding(float seed = 1f, int width = EmbeddingDimensions.VectorDimension)
    {
        float[] vector = new float[width];
        Array.Fill(vector, seed);
        return vector;
    }
}






/// <summary>
///     Keeps the vector helpers beside the tests that use them.
/// </summary>
internal static class SqlVectorTestExtensions
{
    public static SqlVector<float> ToSqlVector(this float[] embedding) => new(embedding);
}
