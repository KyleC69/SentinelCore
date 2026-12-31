// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:      SentinelMafSkillSourceTests.cs
// Author: Kyle L. Crowder
// Build Num:  121706

using Microsoft.Agents.AI;
using SentinelCore.Orchestrations.Skills;





namespace SentinelCore.Tests;





/// <summary>
///     Verifies the adapter that maps the Intelligence binary's skills ABI onto the MAF skills
///     surface over a faked port: no native binary takes part.
/// </summary>
[TestClass]
public sealed class SentinelMafSkillSourceTests
{



    private const string ManifestJson =
        """{"revision":"1","skills":[{"id":"windows-registry-forensics","name":"Windows Registry Forensics","version":"1.0.0","tags":["Forensics","Knowledge"],"description":"Recover evidence from Windows registry hives."},{"id":"process-triage","name":"Process Triage","version":"1.0.0","tags":["Execution","Forensics"],"description":"Triage the live process tree."}]}""";



    /// <summary>The document the real binary serves: frontmatter fence, then the body.</summary>
    private const string RegistrySkillDocument = """
        ---
        name: windows-registry-forensics
        description: Recover evidence from Windows registry hives.
        ---

        # Windows registry forensics

        Capture hives before interpreting them.
        """;



    private const string ProcessTriageDocument = """
        ---
        name: process-triage
        description: Triage the live process tree.
        ---

        # Process triage

        Ancestry outranks name.
        """;













    /// <summary>
    ///     The catalogue is the manifest payload mapped onto typed entries, in ABI order.
    /// </summary>
    [TestMethod]
    public void GetCatalogue_MapsManifestOntoTypedEntries()
    {
        SentinelMafSkillSource source = CreateSource(new FakeSkillsAbi { ManifestJson = ManifestJson });

        IReadOnlyList<SentinelSkillEntry> catalogue = source.GetCatalogue();

        Assert.AreEqual(2, catalogue.Count);
        Assert.AreEqual("windows-registry-forensics", catalogue[0].Id);
        Assert.AreEqual("Windows Registry Forensics", catalogue[0].Name);
        Assert.AreEqual("1.0.0", catalogue[0].Version);
        CollectionAssert.AreEquivalent(new[] { "Forensics", "Knowledge" }, catalogue[0].Tags.ToArray());
        Assert.AreEqual("Recover evidence from Windows registry hives.", catalogue[0].Description);
    }





    /// <summary>
    ///     An unavailable binary is a normal state, surfacing as an empty catalogue.
    /// </summary>
    [TestMethod]
    public void GetCatalogue_AbiUnavailable_YieldsEmptyCatalogue()
    {
        foreach (string? manifest in new[] { null, string.Empty, "{}" })
        {
            SentinelMafSkillSource source = CreateSource(new FakeSkillsAbi { ManifestJson = manifest });
            Assert.AreEqual(0, source.GetCatalogue().Count, $"Manifest '{manifest}' should produce an empty catalogue.");
        }
    }





    /// <summary>
    ///     A manifest entry without an id is skipped, not fatal — a single content defect in the
    ///     private binary degrades one skill, never the host.
    /// </summary>
    [TestMethod]
    public void GetCatalogue_EntryWithoutId_IsSkipped()
    {
        const string json = """{"revision":"1","skills":[{"id":null,"name":"Headless","version":"1.0.0","tags":[],"description":"None."},{"id":"process-triage","name":"Process Triage","version":"1.0.0","tags":[],"description":"Triage the live process tree."}]}""";
        SentinelMafSkillSource source = CreateSource(new FakeSkillsAbi { ManifestJson = json });

        IReadOnlyList<SentinelSkillEntry> catalogue = source.GetCatalogue();

        Assert.AreEqual(1, catalogue.Count);
        Assert.AreEqual("process-triage", catalogue[0].Id);
    }





    /// <summary>
    ///     Selection is a pass-through to the binary's policy; an unavailable binary yields an
    ///     empty answer, never an exception.
    /// </summary>
    [TestMethod]
    public void Select_HonoursBinaryPolicy_AndEmptyWhenUnavailable()
    {
        SentinelMafSkillSource policySource = CreateSource(new FakeSkillsAbi { ManifestJson = ManifestJson, SelectionJson = """{"ids":["process-triage"]}""" });
        Assert.AreEqual("process-triage", policySource.Select(["Forensics"]).Single());

        SentinelMafSkillSource unconfiguredSource = CreateSource(new FakeSkillsAbi());
        Assert.AreEqual(0, unconfiguredSource.Select(["Forensics"]).Count);
        Assert.AreEqual(0, CreateSource(new FakeSkillsAbi { ManifestJson = ManifestJson, SelectionJson = """{"ids":[]}""" }).Select(["Forensics"]).Count);
    }















    /// <summary>
    ///     Hydration yields one MAF skill per servable catalogue entry, with MAF holding the
    ///     authoritative frontmatter.
    /// </summary>
    [TestMethod]
    public async Task HydrateSkills_BuildsOneMafSkillPerServableEntry()
    {
        SentinelMafSkillSource source = CreateSource(AbiWithBothSkills());

        IReadOnlyList<AgentSkill> skills = source.HydrateSkills();

        Assert.AreEqual(2, skills.Count);
        AgentSkill registry = skills.Single(s => s.Frontmatter.Name == "windows-registry-forensics");
        Assert.AreEqual("Recover evidence from Windows registry hives.", registry.Frontmatter.Description);
    }







    /// <summary>
    ///     The composed skill carries the document body, and the frontmatter text is not doubled
    ///     into the instructions — the ABI serves the whole document and the adapter slices the
    ///     fence rather than re-parsing the schema.
    /// </summary>
    [TestMethod]
    public async Task HydratedSkill_ContentCarriesBodyWithoutFrontmatterDuplication()
    {
        SentinelMafSkillSource source = CreateSource(AbiWithBothSkills());
        AgentSkill registry = source.HydrateSkills().Single(s => s.Frontmatter.Name == "windows-registry-forensics");

        string content = await registry.GetContentAsync(CancellationToken.None).ConfigureAwait(false);

        StringAssert.Contains(content, "# Windows registry forensics");
        StringAssert.Contains(content, "Capture hives before interpreting them.");
        Assert.IsFalse(content.Contains("description: Recover evidence", StringComparison.Ordinal),
            "The frontmatter text must not leak into the composed skill content.");
    }







    /// <summary>
    ///     A catalogue entry whose document is unavailable is logged and skipped.
    /// </summary>
    [TestMethod]
    public void HydrateSkills_MissingDocument_IsSkipped()
    {
        FakeSkillsAbi abi = AbiWithBothSkills();
        abi.ContentMap.Clear();
        SentinelMafSkillSource source = CreateSource(abi);

        Assert.AreEqual(0, source.HydrateSkills().Count);
    }







    /// <summary>
    ///     A catalogue entry without a discovery description is skipped — MAF's frontmatter
    ///     constructor requires one.
    /// </summary>
    [TestMethod]
    public void HydrateSkills_EntryWithoutDescription_IsSkipped()
    {
        const string json = """{"revision":"1","skills":[{"id":"windows-registry-forensics","name":"Windows Registry Forensics","version":"1.0.0","tags":[],"description":null}]}""";
        FakeSkillsAbi abi = new() { ManifestJson = json };
        abi.ContentMap["windows-registry-forensics"] = RegistrySkillDocument;
        SentinelMafSkillSource source = CreateSource(abi);

        Assert.AreEqual(0, source.HydrateSkills().Count);
    }







    /// <summary>
    ///     MAF's frontmatter constructor is the schema authority: when it rejects a skill name the
    ///     adapter skips the skill instead of failing the host.
    /// </summary>
    [TestMethod]
    public void HydrateSkills_MafRejectedName_IsSkipped()
    {
        const string badNameJson = """{"revision":"1","skills":[{"id":"Not Kebab Case!","name":"Broken","version":"1.0.0","tags":[],"description":"A name MAF rejects."}]}""";
        FakeSkillsAbi abi = new() { ManifestJson = badNameJson };
        abi.ContentMap["Not Kebab Case!"] = RegistrySkillDocument;
        SentinelMafSkillSource source = CreateSource(abi);

        Assert.AreEqual(0, source.HydrateSkills().Count);
    }







    /// <summary>
    ///     The fence slice: LF and CRLF documents both yield the body, and a document without a
    ///     well-formed opening fence passes through whole.
    /// </summary>
    [TestMethod]
    public void GetSkillBody_SlicesAtClosingFence_ForLfAndCrlf()
    {
        const string lf = "---\nname: x\ndescription: y\n---\n\nBODY";
        const string crlf = "---\r\nname: x\r\ndescription: y\r\n---\r\n\r\nBODY";

        Assert.AreEqual("BODY", SentinelMafSkillSource.GetSkillBody(lf));
        Assert.AreEqual("BODY", SentinelMafSkillSource.GetSkillBody(crlf));
    }





    /// <summary>
    ///     A document without a frontmatter fence is served whole rather than guessed at.
    /// </summary>
    [TestMethod]
    public void GetSkillBody_NoOpeningFence_PassesThroughWhole()
    {
        Assert.AreEqual("Just a body.", SentinelMafSkillSource.GetSkillBody("Just a body."));
    }





    /// <summary>
    ///     The public hydrate-to-source path returns MAF's disk-free in-memory source, the only
    ///     skills source allowed here.
    /// </summary>
    [TestMethod]
    public void CreateSkillsSource_ReturnsMafMemorySource()
    {
        Assert.IsInstanceOfType(CreateSource(AbiWithBothSkills()).CreateSkillsSource(), typeof(AgentInMemorySkillsSource));
    }













    private static SentinelMafSkillSource CreateSource(FakeSkillsAbi abi)
    {
        return new SentinelMafSkillSource(abi);
    }





    private static FakeSkillsAbi AbiWithBothSkills()
    {
        FakeSkillsAbi abi = new() { ManifestJson = ManifestJson };
        abi.ContentMap["windows-registry-forensics"] = RegistrySkillDocument;
        abi.ContentMap["process-triage"] = ProcessTriageDocument;
        return abi;
    }





    /// <summary>
    ///     A scripted port, mirroring the ABI's documented null semantics without a native binary.
    /// </summary>
    private sealed class FakeSkillsAbi : ISentinelSkillsAbi
    {



        public string? ManifestJson { get; init; }





        public string? SelectionJson { get; init; }





        public Dictionary<string, string> ContentMap { get; } = new(StringComparer.OrdinalIgnoreCase);





        public string? Manifest()
        {
            return ManifestJson;
        }





        public string? Content(string skillId)
        {
            return ContentMap.GetValueOrDefault(skillId ?? string.Empty);
        }





        public string? Select(IEnumerable<string> requestedTags)
        {
            return SelectionJson;
        }
    }
}
