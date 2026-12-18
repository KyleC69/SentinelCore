// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         EmbeddingCardHealthMonitorTests.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using Microsoft.Extensions.Logging.Abstractions;

using SentinelCore.Orchestrations.Infrastructure.Providers;





namespace SentinelCore.Tests;





/// <summary>
///     Verifies the shared card-health recorder: loud, specific, deduplicated, and honest about the
///     unknown state.
/// </summary>
/// <remarks>
///     The gate reads this recorder to raise system degradation, so its contract is an operator-visible
///     surface: one failing card is one finding, a never-exercised card is never reported healthy, and
///     recovery is real.
/// </remarks>
[TestClass]
public sealed class EmbeddingCardHealthMonitorTests
{
    private static EmbeddingCardHealthMonitor Monitor() => new(NullLogger<EmbeddingCardHealthMonitor>.Instance);





    /// <summary>
    ///     A never-exercised card must not be reported healthy.
    /// </summary>
    [TestMethod]
    public void IsKnownHealthy_BeforeAnyReport_IsFalse()
    {
        // Arrange
        EmbeddingCardHealthMonitor monitor = Monitor();

        // Act + Assert
        Assert.IsFalse(monitor.IsKnownHealthy, "Health unknown must not masquerade as healthy.");
        Assert.IsNull(monitor.Problem);
        Assert.IsEmpty(monitor.ModelId);
        Assert.IsNull(monitor.CheckedAtUtc);
    }





    /// <summary>
    ///     A passing vector is the card's validation: the monitor becomes healthy with the model named.
    /// </summary>
    [TestMethod]
    public void ReportHealthy_KnownGoodVector_BecomesHealthy()
    {
        // Arrange
        EmbeddingCardHealthMonitor monitor = Monitor();

        // Act
        monitor.ReportHealthy("mxbai-embed-large:latest");

        // Assert
        Assert.IsTrue(monitor.IsKnownHealthy, "A vector that passed the dimension gate validates the card.");
        Assert.AreEqual("mxbai-embed-large:latest", monitor.ModelId);
        Assert.IsNull(monitor.Problem);
        Assert.IsNotNull(monitor.CheckedAtUtc);
    }





    /// <summary>
    ///     A problem makes the card degraded with the reason carried to the operator.
    /// </summary>
    [TestMethod]
    public void ReportProblem_SetsProblemAndUnhealthy()
    {
        // Arrange
        EmbeddingCardHealthMonitor monitor = Monitor();
        monitor.ReportHealthy("mxbai-embed-large:latest");

        // Act
        monitor.ReportProblem("the card emitted 768 components; the platform warrants 1024.");

        // Assert
        Assert.IsFalse(monitor.IsKnownHealthy, "A card producing wrong-width vectors is not usable.");
        Assert.IsNotNull(monitor.Problem);
        StringAssert.Contains(monitor.Problem, "768");
        Assert.IsNotNull(monitor.CheckedAtUtc);
    }





    /// <summary>
    ///     The same problem repeated must produce exactly one Changed event — one failing card is one
    ///     finding, not one per attempted vector.
    /// </summary>
    [TestMethod]
    public void ReportProblem_SameProblemRepeated_RaisesSingleChangedEvent()
    {
        // Arrange
        EmbeddingCardHealthMonitor monitor = Monitor();
        int events = 0;
        monitor.Changed += (_, _) => Interlocked.Increment(ref events);

        // Act
        for (int attempt = 0; attempt < 5; attempt++)
        {
            monitor.ReportProblem("the embedding endpoint is unreachable.");
        }

        // Assert
        Assert.AreEqual(1, events, "A repeated problem must not spam the operator surface.");
    }





    /// <summary>
    ///     A changed problem describes a changed reality and must raise again.
    /// </summary>
    [TestMethod]
    public void ReportProblem_DifferentProblems_RaiseEachTime()
    {
        // Arrange
        EmbeddingCardHealthMonitor monitor = Monitor();
        int events = 0;
        monitor.Changed += (_, _) => Interlocked.Increment(ref events);

        // Act
        monitor.ReportProblem("first problem.");
        monitor.ReportProblem("second problem.");

        // Assert
        Assert.AreEqual(2, events, "A changed problem is a changed reality the operator must hear.");
        StringAssert.Contains(monitor.Problem, "second", "The current problem is what the operator sees.");
    }





    /// <summary>
    ///     A healthy report after a problem is a real recovery, and it raises the change event.
    /// </summary>
    [TestMethod]
    public void ReportHealthy_AfterProblem_RecoversAndRaises()
    {
        // Arrange
        EmbeddingCardHealthMonitor monitor = Monitor();
        monitor.ReportProblem("the embedding endpoint is unreachable.");
        int events = 0;
        monitor.Changed += (_, _) => Interlocked.Increment(ref events);

        // Act
        monitor.ReportHealthy("repaired-model:latest");

        // Assert
        Assert.IsTrue(monitor.IsKnownHealthy, "Recovery must clear the problem without a restart.");
        Assert.IsNull(monitor.Problem);
        Assert.AreEqual("repaired-model:latest", monitor.ModelId);
        Assert.AreEqual(1, events, "The recovery is a change the operator surface must reflect.");
    }





    /// <summary>
    ///     A healthy report when already healthy but for a different model is a change: the comparable
    ///     space changed, and the operator surface must follow.
    /// </summary>
    [TestMethod]
    public void ReportHealthy_DifferentModel_UpdatesAndRaises()
    {
        // Arrange
        EmbeddingCardHealthMonitor monitor = Monitor();
        monitor.ReportHealthy("model-a:latest");
        int events = 0;
        monitor.Changed += (_, _) => Interlocked.Increment(ref events);

        // Act
        monitor.ReportHealthy("model-b:latest");

        // Assert
        Assert.AreEqual(1, events, "The accepted model changed, so the model tag comparability relies on changed too.");
        Assert.AreEqual("model-b:latest", monitor.ModelId);
    }





    /// <summary>
    ///     Blank reports are programming defects, refused immediately.
    /// </summary>
    [TestMethod]
    public void ReportHealthy_BlankModelId_Throws()
    {
        // Arrange
        EmbeddingCardHealthMonitor monitor = Monitor();

        // Act
        void ActWithNull() => monitor.ReportHealthy(null!);
        void ActWithWhitespace() => monitor.ReportHealthy("   ");

        // Assert
        Assert.ThrowsExactly<ArgumentNullException>(ActWithNull);
        Assert.ThrowsExactly<ArgumentException>(ActWithWhitespace);
    }





    /// <summary>
    ///     A blank problem carries no operator value and is refused.
    /// </summary>
    [TestMethod]
    public void ReportProblem_Blank_Throws()
    {
        // Arrange
        EmbeddingCardHealthMonitor monitor = Monitor();

        // Act
        void Act() => monitor.ReportProblem(" ");

        // Assert
        Assert.ThrowsExactly<ArgumentException>(Act);
    }
}
