// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         AgentToolGroupCatalogTests.cs
// Author: Kyle L. Crowder
// Build Num:  121706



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
    ///     Only names carrying a registered prefix are claimed, and the claimed names keep their input order.
    /// </summary>
    [TestMethod]
    public void Claimed_KeepsOnlyNamesCarryingARegisteredPrefix()
    {
        string[] toolNames = ["sc_forensics_read", "SC_Execution_run", "sc_nosuchgroup_probe", "dirlist", "sc_forensics_write"];

        CollectionAssert.AreEqual(new[] { "sc_forensics_read", "SC_Execution_run", "sc_forensics_write" }, AgentToolGroupCatalog.Claimed(toolNames).ToList());
    }








    /// <summary>Rejects a null live catalogue for <see cref="AgentToolGroupCatalog.Claimed" />.</summary>
    [TestMethod]
    public void Claimed_RejectsANullToolNameList()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => AgentToolGroupCatalog.Claimed(null!));
    }








    /// <summary>
    ///     The alias must not masquerade as a registered group in single-group lookups: the error has to say the
    ///     name is the catch-all alias and where it is accepted.
    /// </summary>
    [TestMethod]
    public void FindRequired_AllAlias_ThrowsWithAnActionableMessage()
    {
        InvalidOperationException exception = Assert.ThrowsExactly<InvalidOperationException>(() => AgentToolGroupCatalog.FindRequired("All"));

        Assert.IsTrue(exception.Message.Contains("reserved alias", StringComparison.Ordinal), $"The error must identify 'All' as the reserved alias: {exception.Message}");
        Assert.IsTrue(exception.Message.Contains(nameof(AgentToolGroupCatalog.Resolve), StringComparison.Ordinal), $"The error must point at the alias-aware resolution entry point: {exception.Message}");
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
    ///     The reserved alias matches by name ignoring casing and surrounding whitespace, and never matches a
    ///     name that merely starts with it.
    /// </summary>
    [TestMethod]
    public void IsAllAlias_AcceptsCasingAndWhitespaceVariantsOnly()
    {
        Assert.IsTrue(AgentToolGroupCatalog.IsAllAlias("All"));
        Assert.IsTrue(AgentToolGroupCatalog.IsAllAlias(" ALL "));
        Assert.IsTrue(AgentToolGroupCatalog.IsAllAlias("all"));
        Assert.IsFalse(AgentToolGroupCatalog.IsAllAlias("AllTools"));
        Assert.IsFalse(AgentToolGroupCatalog.IsAllAlias(string.Empty));
        Assert.IsFalse(AgentToolGroupCatalog.IsAllAlias(null));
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
    ///     The reserved alias resolves to every registered group in declaration order: the group-list path must
    ///     stay equivalent to the prefix-based catch-all.
    /// </summary>
    [TestMethod]
    public void Resolve_AllAlias_ExpandsToEveryRegisteredGroup()
    {
        foreach (string alias in new[] { "All", " ALL ", "all" })
        {
            IReadOnlyList<AgentToolGroup> resolved = AgentToolGroupCatalog.Resolve([alias]);

            CollectionAssert.AreEqual(AgentToolGroupCatalog.Names.ToList(), resolved.Select(group => group.Name).ToList());
        }
    }








    /// <summary>An empty name list resolves to an empty set rather than throwing or binding everything.</summary>
    [TestMethod]
    public void Resolve_EmptyList_ReturnsAnEmptySet()
    {
        Assert.AreEqual(0, AgentToolGroupCatalog.Resolve([]).Count);
    }








    /// <summary>
    ///     A name list that mixes the alias with registered groups resolves every group exactly once, keeping
    ///     first-occurrence order.
    /// </summary>
    [TestMethod]
    public void Resolve_MixedAliasAndNames_ExpandsWithoutDuplicates()
    {
        IReadOnlyList<AgentToolGroup> resolved = AgentToolGroupCatalog.Resolve(["Utilities", "all", "Forensics"]);

        List<string> expected = ["Utilities", .. AgentToolGroupCatalog.Names.Where(name => !string.Equals(name, "Utilities", StringComparison.OrdinalIgnoreCase))];

        CollectionAssert.AreEqual(expected, resolved.Select(group => group.Name).ToList());
        Assert.AreEqual(expected.Count, resolved.Select(group => group.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count(), "The alias expansion must not duplicate a group named alongside it.");
    }








    /// <summary>
    ///     Registered names resolve to the catalog's own group instances, and no other group is bound.
    /// </summary>
    [TestMethod]
    public void Resolve_NamesOnly_ResolvesTheCatalogGroupInstances()
    {
        IReadOnlyList<AgentToolGroup> resolved = AgentToolGroupCatalog.Resolve(["Forensics", "Utilities"]);

        Assert.AreEqual(2, resolved.Count);
        Assert.AreSame(AgentToolGroupCatalog.FindRequired("Forensics"), resolved.Single(group => string.Equals(group.Name, "Forensics", StringComparison.OrdinalIgnoreCase)));
        Assert.AreSame(AgentToolGroupCatalog.FindRequired("Utilities"), resolved.Single(group => string.Equals(group.Name, "Utilities", StringComparison.OrdinalIgnoreCase)));
    }








    /// <summary>Rejects a null name list for <see cref="AgentToolGroupCatalog.Resolve" />.</summary>
    [TestMethod]
    public void Resolve_RejectsANullNameList()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => AgentToolGroupCatalog.Resolve(null!));
    }








    /// <summary>
    ///     An unknown name in a resolved list is the same configuration defect as for a single lookup, so the
    ///     error names every registered group.
    /// </summary>
    [TestMethod]
    public void Resolve_UnknownName_ThrowsAndNamesTheRegisteredGroups()
    {
        InvalidOperationException exception = Assert.ThrowsExactly<InvalidOperationException>(() => AgentToolGroupCatalog.Resolve(["Forensics", "NoSuchGroup"]));

        Assert.IsTrue(exception.Message.Contains("NoSuchGroup", StringComparison.Ordinal), $"The error must name the offending group: {exception.Message}");

        foreach (string name in AgentToolGroupCatalog.Names)
        {
            Assert.IsTrue(exception.Message.Contains(name, StringComparison.Ordinal), $"The error message must list the registered group '{name}': {exception.Message}");
        }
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








    /// <summary>Rejects a null live catalogue for <see cref="AgentToolGroupCatalog.Suspect" />.</summary>
    [TestMethod]
    public void Suspect_RejectsANullToolNameList()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => AgentToolGroupCatalog.Suspect(null!));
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








    /// <summary>Rejects a null live catalogue for <see cref="AgentToolGroupCatalog.Uncategorized" />.</summary>
    [TestMethod]
    public void Uncategorized_RejectsANullToolNameList()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => AgentToolGroupCatalog.Uncategorized(null!));
    }
}