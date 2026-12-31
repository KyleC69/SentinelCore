// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:      Skills/SentinelMafSkillSource.cs
// Author: Kyle L. Crowder
// Build Num:  121706

using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;





namespace SentinelCore.Orchestrations.Skills;





/// <summary>
///     One catalogue entry as the host sees it: the identity fields of a skill served by the
///     Intelligence binary, without its document body — bodies are fetched per id and parsed by
///     MAF, never by this adapter.
/// </summary>
public sealed record SentinelSkillEntry(
    string Id,
    string Name,
    string Version,
    IReadOnlyList<string> Tags,
    string Description);








/// <summary>
///     Maps the Intelligence ABI's skills payload onto the MAF skills surface. Fetches documents
///     through <see cref="ISentinelSkillsAbi" />, hands MAF the frontmatter identity fields for its
///     public, spec-validating constructor (the Agent Skills schema belongs to MAF and is never
///     re-implemented or re-validated here), and hydrates <see cref="AgentInMemorySkillsSource" /> —
///     the disk-free skills source, matching the binary's "skills are never on disk" posture.
///     Selection is submitted to the binary; this class submits requests and never filters locally.
/// </summary>
public sealed class SentinelMafSkillSource
{





    private readonly ISentinelSkillsAbi _abi;





    private readonly ILogger _logger;





    /// <summary>
    ///     Creates the adapter over one ABI port.
    /// </summary>
    /// <param name="abi">The port to the Intelligence binary.</param>
    /// <param name="logger">The site's logger; a null logger when omitted.</param>
    public SentinelMafSkillSource(ISentinelSkillsAbi abi, ILogger? logger = null)
    {
        _abi = abi ?? throw new ArgumentNullException(nameof(abi));
        _logger = logger ?? NullLogger.Instance;
    }







    /// <summary>
    ///     The skill identities the binary currently serves, in catalogue order, empty when the
    ///     binary is unavailable.
    /// </summary>
    public IReadOnlyList<SentinelSkillEntry> GetCatalogue()
    {
        string? manifestJson = _abi.Manifest();
        if (string.IsNullOrEmpty(manifestJson))
        {
            return [];
        }

        ManifestBody? manifest = JsonSerializer.Deserialize<ManifestBody>(manifestJson);
        if (manifest?.Skills is not { Count: > 0 })
        {
            return [];
        }

        List<SentinelSkillEntry> entries = [];
        foreach (EntryBody body in manifest.Skills)
        {
            if (string.IsNullOrEmpty(body.Id))
            {
                _logger.LogWarning("The skills manifest carries an entry without an id; the entry is skipped.");
                continue;
            }

            entries.Add(new SentinelSkillEntry(
                body.Id,
                body.Name ?? string.Empty,
                body.Version ?? string.Empty,
                body.Tags ?? [],
                body.Description ?? string.Empty));
        }

        return entries;
    }







    /// <summary>
    ///     The ids the binary's selection policy yields for the requested tags, empty when the
    ///     binary is unavailable or no skill matches — an empty list is a normal answer.
    /// </summary>
    public IReadOnlyList<string> Select(IEnumerable<string> requestedTags)
    {
        string? json = _abi.Select(requestedTags);
        if (string.IsNullOrEmpty(json))
        {
            return [];
        }

        SelectionBody? selection = JsonSerializer.Deserialize<SelectionBody>(json);
        return selection?.Ids ?? [];
    }







    /// <summary>
    ///     Hydrates the MAF in-memory skills source from the binary. A missing document or
    ///     unparsable frontmatter is logged and skipped — it is a content defect of the private
    ///     binary that must degrade a single skill, never the host.
    /// </summary>
    /// <returns>The source to hand to MAF's skills provider.</returns>
    public AgentInMemorySkillsSource CreateSkillsSource()
    {
        return new AgentInMemorySkillsSource(HydrateSkills());
    }







    /// <summary>
    ///     The hydrated MAF skills the binary currently serves. Separated from
    ///     <see cref="CreateSkillsSource" /> so tests can assert on the instances without
    ///     fabricating a MAF runtime context.
    /// </summary>
    internal IReadOnlyList<AgentSkill> HydrateSkills()
    {
        List<AgentSkill> skills = [];
        foreach (SentinelSkillEntry entry in GetCatalogue())
        {
            string? document = _abi.Content(entry.Id);
            if (string.IsNullOrEmpty(document))
            {
                _logger.LogWarning("Skill '{SkillId}' is in the catalogue but its document is unavailable; the skill is skipped.", entry.Id);
                continue;
            }

            if (string.IsNullOrWhiteSpace(entry.Description))
            {
                _logger.LogWarning("Skill '{SkillId}' is catalogued without a discovery description; the skill is skipped.", entry.Id);
                continue;
            }

            AgentSkillFrontmatter frontmatter;
            try
            {
                // MAF's constructor is the schema authority: it validates name and description
                // against the Agent Skills specification and throws on violation. The id doubles
                // as the kebab-case skill name, mirroring the document's own frontmatter.
                frontmatter = new AgentSkillFrontmatter(entry.Id, entry.Description, null);
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Skill '{SkillId}' frontmatter violates MAF's Agent Skills validation; the skill is skipped.", entry.Id);
                continue;
            }

            skills.Add(new AgentInlineSkill(frontmatter, GetSkillBody(document)));
        }

        return skills;
    }







    /// <summary>
    ///     Splits the document body off the frontmatter fence. This is slicing at the
    ///     <c>---</c> delimiter, not schema parsing — the frontmatter schema is MAF's, and its
    ///     constructor has already validated the identity fields MAF requires. A document without a
    ///     well-formed opening fence passes through whole rather than being guessed at.
    /// </summary>
    internal static string GetSkillBody(string document)
    {
        if (!document.StartsWith("---", StringComparison.Ordinal))
        {
            return document;
        }

        int fenceEnd = document.IndexOf("\n---", StringComparison.Ordinal);
        if (fenceEnd < 0)
        {
            return document;
        }

        int bodyStart = fenceEnd + "\n---".Length;
        if (bodyStart < document.Length && document[bodyStart] == '\r')
        {
            bodyStart++;
        }

        if (bodyStart < document.Length && document[bodyStart] == '\n')
        {
            bodyStart++;
        }

        // The blank separator between the closing fence and the body is authoring convention,
        // not body content; markdown bodies never meaningfully start with blank lines.
        return document[bodyStart..].TrimStart('\r', '\n');
    }








    /// <summary>The shape of the sci_skills_manifest payload, pinned to the ABI text.</summary>
    private sealed record ManifestBody(
        [property: JsonPropertyName("revision")] string? Revision,
        [property: JsonPropertyName("skills")] List<EntryBody>? Skills);





    /// <summary>One manifest entry's shape, pinned to the ABI text.</summary>
    private sealed record EntryBody(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("version")] string? Version,
        [property: JsonPropertyName("tags")] List<string>? Tags,
        [property: JsonPropertyName("description")] string? Description);





    /// <summary>The shape of the <c>sci_skills_select</c> payload, pinned to the ABI text.</summary>
    private sealed record SelectionBody(
        [property: JsonPropertyName("ids")] List<string>? Ids);
}
