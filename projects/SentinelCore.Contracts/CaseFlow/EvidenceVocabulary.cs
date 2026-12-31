// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         EvidenceVocabulary.cs
// Author: Kyle L. Crowder
// Build Num:  121706



namespace SentinelCore.Contracts.CaseFlow;





/// <summary>
///     The canonical values the investigation report uses for the two graded <see cref="Evidence" /> fields.
/// </summary>
/// <remarks>
///     These are strings, not enums, because the columns are free text and the report format is still settling:
///     a stored value that predates a vocabulary change must still read back. The vocabulary exists so the
///     prompts, the module, and any report renderer agree on one spelling instead of each inventing its own.
/// </remarks>
public static class EvidenceVocabulary
{
    /// <summary>
    ///     The evidence classifications the report distinguishes.
    /// </summary>
    public static IReadOnlyList<string> Classifications { get; } =
    [
            "Direct Evidence",
            "Correlated Evidence",
            "Circumstantial Evidence",
            "Contradictory Evidence"
    ];





    /// <summary>
    ///     The reliability gradings the report distinguishes.
    /// </summary>
    public static IReadOnlyList<string> ReliabilityLevels { get; } = ["High", "Medium", "Low"];
}
