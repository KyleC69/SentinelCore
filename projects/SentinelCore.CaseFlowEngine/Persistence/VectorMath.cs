// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         VectorMath.cs
// Author: Kyle L. Crowder
// Build Num:  112518



namespace SentinelCore.CaseFlowEngine.Persistence;





/// <summary>
///     Similarity mathematics shared by the persistence stores that compare embedding vectors.
/// </summary>
/// <remarks>
///     Extracted so <see cref="PatternMemoryStore" /> and <see cref="WhitelistStore" /> rank candidates the same
///     way; two copies of a similarity metric silently drift apart otherwise.
/// </remarks>
public static class VectorMath
{

    /// <summary>
    ///     Computes the cosine similarity between two embedding vectors.
    /// </summary>
    /// <param name="a">The first embedding vector.</param>
    /// <param name="b">The second embedding vector.</param>
    /// <returns>
    ///     The cosine of the angle between the vectors, in the range <c>-1</c> to <c>1</c>, or <c>0</c> when the
    ///     vectors differ in length, either is empty, or either has zero magnitude.
    /// </returns>
    /// <remarks>
    ///     A negative score means the vectors point away from each other, so callers that compare against a
    ///     positive threshold (the whitelist, pattern memory ranking) simply never accept one. The value is
    ///     left unclamped so the metric stays mathematically honest.
    /// </remarks>
    public static double CosineSimilarity(float[] a, float[] b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);

        if (a.Length != b.Length || a.Length == 0)
        {
            return 0;
        }

        double dot = 0;
        double normA = 0;
        double normB = 0;

        for (int i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }

        double denominator = Math.Sqrt(normA) * Math.Sqrt(normB);
        return denominator == 0 ? 0 : dot / denominator;
    }

}
