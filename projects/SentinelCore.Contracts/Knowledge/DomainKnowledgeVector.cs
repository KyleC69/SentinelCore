// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         DomainKnowledgeVector.cs
// Author: Kyle L. Crowder
// Build Num:  120221



namespace SentinelCore.Contracts.Knowledge;





/// <summary>
///     The single source of truth for the shape of a knowledge embedding vector.
/// </summary>
/// <remarks>
///     The dimension previously existed only as the literal <c>1024</c> repeated across entity, fluent
///     configuration and migration files, with the embedding model identified somewhere else entirely and
///     nothing cross-checking the two. A model returning a vector of the wrong length therefore reached SQL
///     Server unchecked, and the similarity maths that later compared it silently reported <c>0</c> instead
///     of failing. This type exists so the dimension has exactly one definition, and so a mismatch is a
///     loud, testable refusal at the store boundary.
/// </remarks>
public static class DomainKnowledgeVector
{

    /// <summary>
    ///     The number of <see cref="float" /> components in every knowledge embedding vector.
    /// </summary>
    /// <remarks>
    ///     Fixed at 1024 to match the <c>vector(1024, float32)</c> columns. Changing the embedding model to
    ///     one with a different output width requires a schema change and a full re-embed, so the constant is
    ///     deliberately not configurable.
    /// </remarks>
    public const int Dimensions = 1024;








    /// <summary>
    ///     Determines whether a vector is exactly <see cref="Dimensions" /> components long.
    /// </summary>
    /// <param name="embedding">The vector to test. May be <see langword="null" />.</param>
    /// <returns>
    ///     <see langword="true" /> when <paramref name="embedding" /> is non-null and exactly
    ///     <see cref="Dimensions" /> components long; otherwise <see langword="false" />.
    /// </returns>
    public static bool IsValidDimension(ReadOnlySpan<float> embedding)
    {
        return embedding.Length == Dimensions;
    }








    /// <summary>
    ///     Throws when a vector is present but has the wrong number of components.
    /// </summary>
    /// <param name="embedding">The vector to validate. <see langword="null" /> is accepted and ignored.</param>
    /// <param name="parameterName">The caller's parameter name, surfaced on the exception.</param>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="embedding" /> is non-null and its length is not <see cref="Dimensions" />.
    /// </exception>
    public static void ThrowIfInvalidDimension(ReadOnlySpan<float> embedding, string parameterName)
    {
        if (!embedding.IsEmpty && !IsValidDimension(embedding))
        {
            throw new ArgumentException($"Embedding must contain exactly {Dimensions} components, but contained {embedding.Length}.", parameterName);
        }
    }
}