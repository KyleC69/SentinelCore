// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         VectorMathTests.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.CaseFlowEngine.Persistence;




namespace SentinelCore.Tests;





/// <summary>
///     Verifies the similarity metric shared by pattern memory and the signal whitelist.
/// </summary>
/// <remarks>
///     The whitelist threshold is expressed as a cosine similarity, so the metric's edge behaviour is part of
///     the component's contract: identical vectors must score one, orthogonal vectors zero, and mismatched
///     shapes must be rejected rather than scored.
/// </remarks>
[TestClass]
public sealed class VectorMathTests
{



    /// <summary>
    ///     Vectors from different embedding models have different shapes and must never be scored.
    /// </summary>
    [TestMethod]
    public void CosineSimilarity_DifferentLengths_ReturnsZero()
    {
        // Arrange
        float[] first = [1f, 2f, 3f];
        float[] second = [1f, 2f];

        // Act
        double score = VectorMath.CosineSimilarity(first, second);

        // Assert
        Assert.AreEqual(0.0, score, "Incomparable vectors must score zero, so they cannot clear the whitelist threshold.");
    }








    /// <summary>
    ///     Empty input must not throw or divide by zero.
    /// </summary>
    [TestMethod]
    public void CosineSimilarity_EmptyVectors_ReturnsZero()
    {
        // Act
        double score = VectorMath.CosineSimilarity([], []);

        // Assert
        Assert.AreEqual(0.0, score);
    }








    /// <summary>
    ///     Identical vectors are maximally similar.
    /// </summary>
    [TestMethod]
    public void CosineSimilarity_IdenticalVectors_ReturnsOne()
    {
        // Arrange
        float[] vector = [0.2f, 0.4f, 0.6f, 0.8f];

        // Act
        double score = VectorMath.CosineSimilarity(vector, [.. vector]);

        // Assert
        Assert.AreEqual(1.0, score, 1e-6, "A vector is perfectly similar to itself.");
    }








    /// <summary>
    ///     Opposing vectors score minus one, which can never clear a positive whitelist threshold.
    /// </summary>
    [TestMethod]
    public void CosineSimilarity_OpposingVectors_ScoresBelowAnyThreshold()
    {
        // Arrange
        float[] forward = [1f, 0f, 0f];

        // Act
        double score = VectorMath.CosineSimilarity(forward, [-1f, 0f, 0f]);

        // Assert
        Assert.AreEqual(-1.0, score, 1e-6, "Opposing vectors are anti-parallel.");
        Assert.IsTrue(score < 0.92, "An anti-parallel score can never clear the whitelist threshold.");
    }








    /// <summary>
    ///     A zero vector carries no direction and must not produce a NaN score that would poison a comparison.
    /// </summary>
    [TestMethod]
    public void CosineSimilarity_ZeroVector_ReturnsZero()
    {
        // Arrange
        float[] zero = [0f, 0f, 0f];

        // Act
        double score = VectorMath.CosineSimilarity(zero, [1f, 2f, 3f]);

        // Assert
        Assert.AreEqual(0.0, score);
        Assert.IsFalse(double.IsNaN(score), "A zero vector must not yield NaN.");
    }
}