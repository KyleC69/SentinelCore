// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         EmbeddingDimensions.cs
// Author: Kyle L. Crowder
// Build Num:  121707



namespace SentinelCore.Contracts;





/// <summary>
///     The platform embedding dimension. Every embedding column, every stored vector, and every query
///     vector is exactly this many components; the dimension cannot vary at runtime, and a change to it
///     is a storage schema migration with a full re-embedding — never a card edit.
/// </summary>
/// <remarks>
///     The embedding card warrants this dimension: the first generation through a card validates it, and
///     every vector is measured against it before anything is stored. This is the neutral home of the
///     number so no domain (knowledge, pattern memory, signals) owns a private copy of it.
/// </remarks>
public static class EmbeddingDimensions
{
    /// <summary>
    ///     Gets the number of components in every embedding the platform produces, stores, or compares.
    /// </summary>
    public const int VectorDimension = 1024;
}
