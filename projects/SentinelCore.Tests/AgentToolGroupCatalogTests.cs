// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         AgentToolGroupCatalogTests.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.Orchestrations.Abstractions;





namespace SentinelCore.Tests;





/// <summary>
///     Verifies the registered tool group catalogue and its classification helpers.
/// </summary>
/// <remarks>
///     <para>
///         Every test touches the catalogue's static surface, so type initialization is exercised on each run:
///         the initializer order between the group instances, <see cref="AgentToolGroupCatalog.All" /> and
///         <see cref="AgentToolGroupCatalog.Names" /> is load-bearing and has crashed the type before.
///     </para>
/// </remarks>
[TestClass]
public sealed class AgentToolGroupCatalogTests
{



    /// <summary>
    ///     'Names' must be exactly the names of the registered groups: its initializer projects them out of
    ///     'All', so a broken initialization order surfaces here as a crash, a mismatch or a null entry.
    /// </summary>
    [TestMethod]
    public void Names_MatchTheRegisteredGroups()
    {
        IReadOnlyList<AgentToolGroup> groups = AgentToolGroupCatalog.All;
        IReadOnlyList<string> names = AgentToolGroupCatalog.Names;

        Assert.IsTrue(groups.Count > 0, "The catalogue must register at least one group.");
        CollectionAssert.AreEqual(groups.Select(group => group.Name).ToList(), names.ToList());
        Assert.IsTrue(names.All(name => !string.IsNullOrWhiteSpace(name)), "A registered group carries no usable name.");
    }



    /// <summary>
    ///     A registered group must never be a half-initialized entry: every group carries a name, a description
    ///     and the prefix derived from its name.
    /// </summary>
    [TestMethod]
    public void All_ContainsOnlyFullyDerivedGroups()
    {
        foreach (AgentToolGroup group in AgentToolGroupCatalog.All)
        {
            Assert.IsNotNull(group, "The catalogue contains a null group entry.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(group.Name), $"A registered group has no name: '{group}'.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(group.Description), $"The group '{group.Name}' has no description.");
            Assert.AreEqual($"{AgentToolGroup.NamePrefixRoot}{group.Name.ToLowerInvariant()}_", group.Prefix, $"The group '{group.Name}' owns an unexpected prefix.");
        }
    }



    /// <summary>
    ///     Group lookup is case-insensitive and ignores surrounding whitespace.
    /// </summary>
    [TestMethod]
    public void Find_IgnoresCasingAndSurroundingWhitespace()
    {
        AgentToolGroup expected = AgentToolGroupCatalog.FindRequired("Forensics");

        Assert.AreSame(expected, AgentToolGroupCatalog.Find("  fOrEnSiCs "));
    }



    /// <summary>
    ///     A name that no group carries resolves to nothing rather than to a wrong group.
    /// </summary>
    [TestMethod]
    public void Find_ReturnsNullForUnknownBlankOrEmptyNames()
    {
        Assert.IsNull(AgentToolGroupCatalog.Find(null));
        Assert.IsNull(AgentToolGroupCatalog.Find(string.Empty));
        Assert.IsNull(AgentToolGroupCatalog.Find("   "));
        Assert.IsNull(AgentToolGroupCatalog.Find("NoSuchGroup"));
    }



    /// <summary>
    ///     Requiring an unknown group is a configuration defect, so the error must name every valid group.
    /// </summary>
    [TestMethod]
    public void FindRequired_UnknownName_ThrowsAndNamesTheRegisteredGroups()
    {
        InvalidOperationException exception = Assert.ThrowsExactly<InvalidOperationException>(() => AgentToolGroupCatalog.FindRequired("NoSuchGroup"));

        foreach (string name in AgentToolGroupCatalog.Names)
        {
            Assert.IsTrue(exception.Message.Contains(name, StringComparison.Ordinal), $"The error message must list the registered group '{name}': {exception.Message}");
        }
    }



    /// <summary>
    ///     Only names carrying a registered prefix are claimed, and the claimed names keep their input order.
    /// </summary>
    [TestMethod]
    public void Claimed_KeepsOnlyNamesCarryingARegisteredPrefix()
    {
        string[] toolNames = ["sc_forensics_read", "SC_Execution_run", "sc_nosuchgroup_probe", "dirlist", "sc_forensics_write"];

        CollectionAssert.AreEqual(new[] { "sc_forensics_read", "SC_Execution_run", "sc_forensics_write" }, AgentToolGroupCatalog.Claimed(toolNames).ToList());
    }



    /// <summary>
    ///     Names that carry the root but claim no group are suspect, including the bare root itself.
    /// </summary>
    [TestMethod]
    public void Suspect_KeepsRootBearingNamesThatNoGroupClaims()
    {
        string[] toolNames = ["sc_forensics_read", "sc_nosuchgroup_probe", "sc_", "dirlist"];

        CollectionAssert.AreEqual(new[] { "sc_nosuchgroup_probe", "sc_" }, AgentToolGroupCatalog.Suspect(toolNames).ToList());
    }



    /// <summary>
    ///     Names foreign to the naming convention are uncategorized, never suspect and never claimed.
    /// </summary>
    [TestMethod]
    public void Uncategorized_KeepsForeignNamesThatCarryNoRoot()
    {
        string[] toolNames = ["sc_forensics_read", "sc_nosuchgroup_probe", "dirlist", "sc_forensics_write"];

        CollectionAssert.AreEqual(new[] { "dirlist" }, AgentToolGroupCatalog.Uncategorized(toolNames).ToList());
    }



    /// <summary>
    ///     The single-name verdict follows the same root and claim rules as the bulk filters.
    /// </summary>
    [TestMethod]
    public void IsSuspect_AppliesTheRootAndClaimRules()
    {
        Assert.IsFalse(AgentToolGroupCatalog.IsSuspect(null));
        Assert.IsFalse(AgentToolGroupCatalog.IsSuspect("sc_forensics_read"));
        Assert.IsTrue(AgentToolGroupCatalog.IsSuspect("sc_nosuchgroup_probe"));
        Assert.IsTrue(AgentToolGroupCatalog.IsSuspect("sc_"));
    }



    /// <summary>Rejects a null live catalogue for <see cref="AgentToolGroupCatalog.Claimed" />.</summary>
    [TestMethod]
    public void Claimed_RejectsANullToolNameList()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => AgentToolGroupCatalog.Claimed(null!));
    }



    /// <summary>Rejects a null live catalogue for <see cref="AgentToolGroupCatalog.Suspect" />.</summary>
    [TestMethod]
    public void Suspect_RejectsANullToolNameList()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => AgentToolGroupCatalog.Suspect(null!));
    }



    /// <summary>Rejects a null live catalogue for <see cref="AgentToolGroupCatalog.Uncategorized" />.</summary>
    [TestMethod]
    public void Uncategorized_RejectsANullToolNameList()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => AgentToolGroupCatalog.Uncategorized(null!));
    }
}
