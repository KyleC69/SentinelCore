// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         SignalTextFingerprintTests.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.Tests;





/// <summary>
///     Verifies the text fingerprint the signal whitelist uses for exact matching.
/// </summary>
/// <remarks>
///     The fingerprint is the contract that lets a verbatim repeat of a signal be recognised without
///     normalising the stored signal text. These tests pin the folding rules so they cannot drift silently.
/// </remarks>
[TestClass]
public sealed class SignalTextFingerprintTests
{



    /// <summary>
    ///     Case and incidental whitespace differences are transport noise and must not defeat a match.
    /// </summary>
    [TestMethod]
    public void Compute_CaseAndWhitespaceVariants_ReturnSameFingerprint()
    {
        // Arrange
        const string canonical = "Disk 3 has bad blocks";
        const string variant = "  DISK    3   Has Bad\tBlocks  ";

        // Act
        string canonicalFingerprint = SignalTextFingerprint.Compute(canonical);
        string variantFingerprint = SignalTextFingerprint.Compute(variant);

        // Assert
        Assert.AreEqual(canonicalFingerprint, variantFingerprint, "Casing and whitespace must not change the fingerprint.");
    }








    /// <summary>
    ///     A materially different signal must not collide with the original.
    /// </summary>
    [TestMethod]
    public void Compute_DifferentText_ReturnsDifferentFingerprint()
    {
        // Arrange
        const string original = "Disk 3 has bad blocks";
        const string different = "Disk 4 has bad blocks";

        // Act
        string originalFingerprint = SignalTextFingerprint.Compute(original);
        string differentFingerprint = SignalTextFingerprint.Compute(different);

        // Assert
        Assert.AreNotEqual(originalFingerprint, differentFingerprint, "Different signals must never share a fingerprint.");
    }








    /// <summary>
    ///     Empty and whitespace-only input must yield an empty fingerprint rather than a hash of nothing.
    /// </summary>
    /// <param name="signal">The null or blank signal under test.</param>
    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("\t\r\n")]
    public void Compute_NullOrWhitespace_ReturnsEmpty(string? signal)
    {
        // Act
        string fingerprint = SignalTextFingerprint.Compute(signal);

        // Assert
        Assert.AreEqual(string.Empty, fingerprint, "There is nothing to fingerprint, so the result must be empty.");
    }








    /// <summary>
    ///     Identical text must always produce the identical fingerprint.
    /// </summary>
    [TestMethod]
    public void Compute_SameText_ReturnsSameFingerprint()
    {
        // Arrange
        const string signal = "Service Control Manager: The Print Spooler service terminated unexpectedly.";

        // Act
        string first = SignalTextFingerprint.Compute(signal);
        string second = SignalTextFingerprint.Compute(signal);

        // Assert
        Assert.AreEqual(first, second, "The fingerprint of identical text must be stable.");
        Assert.AreEqual(64, first.Length, "The fingerprint is a SHA-256 hex digest.");
    }








    /// <summary>
    ///     Folding must preserve the words of the signal in order, so the fingerprint still describes the
    ///     same observation.
    /// </summary>
    [TestMethod]
    public void Fold_PreservesWordsAndOrder()
    {
        // Arrange
        const string signal = "Printer\tSpooler   Service\r\nStopped";

        // Act
        string folded = SignalTextFingerprint.Fold(signal);

        // Assert
        Assert.AreEqual("printer spooler service stopped", folded, "Folding must collapse whitespace and lower-case without reordering words.");
    }
}