// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         SignalVerbatimMappingTests.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.CaseFlowEngine.DBEntities.Data.Entities;
using SentinelCore.CaseFlowEngine.Persistence;
using SentinelCore.Contracts.CaseFlow;




namespace SentinelCore.Tests;





/// <summary>
///     Guards the invariant the whitelist depends on: the persisted signal text is the source text,
///     byte-for-byte, and the fingerprint is derived beside it rather than replacing it.
/// </summary>
/// <remarks>
///     If the classifier or any other stage ever rewrites the text that reaches persistence, whitelist
///     matching silently stops working. This test detects that drift.
/// </remarks>
[TestClass]
public sealed class SignalVerbatimMappingTests
{



    /// <summary>
    ///     A signal flagged as whitelisted must carry that flag through the boundary conversion.
    /// </summary>
    [TestMethod]
    public void ToEntity_AndBack_PreservesWhitelistFlag()
    {
        // Arrange
        Signal signal = new("Benign heartbeat from monitoring agent", "Agent") { IsWhitelisted = true };

        // Act
        SignalEntity entity = signal.ToEntity();
        Signal roundTripped = entity.ToContract();

        // Assert
        Assert.IsTrue(roundTripped.IsWhitelisted, "The whitelist flag must survive the persistence boundary.");
        Assert.AreEqual(signal.SignalText, roundTripped.SignalText, "The signal text must round-trip verbatim.");
    }








    /// <summary>
    ///     A fingerprint must be produced for every persisted signal so exact whitelist matching is always possible.
    /// </summary>
    [TestMethod]
    public void ToEntity_NonEmptyText_AlwaysPopulatesFingerprint()
    {
        // Arrange
        Signal signal = new("Thermal event on CPU package", "AnomalyDetector");

        // Act
        SignalEntity entity = signal.ToEntity();

        // Assert
        Assert.IsFalse(string.IsNullOrWhiteSpace(entity.SignalTextHash), "Every real signal must be matchable by fingerprint.");
    }








    /// <summary>
    ///     Mapping a signal to its entity must preserve the source text exactly and derive the fingerprint
    ///     from the unfolded original.
    /// </summary>
    [TestMethod]
    public void ToEntity_PreservesVerbatimTextAndDerivesFingerprint()
    {
        // Arrange
        const string sourceText = "Event 7031: The  Print Spooler  service terminated unexpectedly.  It has done this 3 time(s).";
        Signal signal = new(sourceText, "UIPrompt");

        // Act
        SignalEntity entity = signal.ToEntity();

        // Assert
        Assert.AreEqual(sourceText, entity.SignalText, "The stored signal text must be the source text, unmodified.");
        Assert.AreEqual(SignalTextFingerprint.Compute(sourceText), entity.SignalTextHash, "The fingerprint is derived beside the text, not instead of it.");
        Assert.AreEqual(sourceText, entity.SignalText, "No normalization may be applied to SignalText.");
    }
}