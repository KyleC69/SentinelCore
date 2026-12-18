// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         AgentPresetToolBoundaryTests.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Agents.AgentPresets;




namespace SentinelCore.Tests;





/// <summary>
///     Verifies the tool-surface boundary of the agent role presets: the report author roles must never be able to
///     reach a case lifecycle tool, while the Core keeps its case authoring contract.
/// </summary>
/// <remarks>
///     <para>
///         The report author composes the report from the team's output and owns no case lifecycle surfaces. Case
///         ids are integers owned by the Case Flow Engine. Exposing the case tools to the report author drove it to
///         call the insert-report tool with a fabricated case id, whose marshaller failure broke the workflow.
///     </para>
///     <para>
///         The assertions run against the registered group catalogue rather than against the preset's group-name
///         list, so a renamed or added case tool stays guarded as long as it carries a registered prefix.
///     </para>
/// </remarks>
[TestClass]
public sealed class AgentPresetToolBoundaryTests
{
    private static readonly string[] CaseToolNames =
    [
            "sc_internal_case_create",
            "sc_internal_case_insert_report",
            "sc_internal_case_insert_pattern_summaries"
    ];








    /// <summary>
    ///     The Aggregator preset instantiates the group workflow's report author and must resolve tool groups that
    ///     claim no case lifecycle tool.
    /// </summary>
    [TestMethod]
    public void AggregatorPreset_ResolvedGroups_ClaimNoCaseTool()
    {
        AssertResolvedGroupsClaimNoCaseTool(AgentPreset.AggregatorAgent);
    }








    private static void AssertResolvedGroupsClaimNoCaseTool(AgentPreset reportAuthorPreset)
    {
        AgentPresetDefinition reportAuthor = AgentPresetDefinition.FromName(reportAuthorPreset);
        IReadOnlyList<AgentToolGroup> resolvedGroups = AgentToolGroupCatalog.Resolve(reportAuthor.ToolGroups);

        Assert.IsTrue(resolvedGroups.Count > 0, $"The '{reportAuthorPreset}' preset resolved no tool group; the boundary test needs at least one bound group to be meaningful.");

        foreach (string caseToolName in CaseToolNames)
        {
            AgentToolGroup? claimingGroup = resolvedGroups.FirstOrDefault(group => group.Claims(caseToolName));

            Assert.IsNull(claimingGroup, $"The '{reportAuthorPreset}' preset must not claim the case tool '{caseToolName}', but the resolved group '{claimingGroup?.Name}' claims it.");
        }
    }








    /// <summary>
    ///     The Core is the platform surface that opens cases, so its preset must keep claiming every case lifecycle
    ///     tool. This guards against over-correcting the report author boundary by regrouping the case tools away
    ///     from the Core.
    /// </summary>
    [TestMethod]
    public void CorePreset_ResolvedGroups_StillClaimEveryCaseTool()
    {
        AgentPresetDefinition core = AgentPresetDefinition.FromName(AgentPreset.CoreAgent);
        IReadOnlyList<AgentToolGroup> resolvedGroups = AgentToolGroupCatalog.Resolve(core.ToolGroups);

        foreach (string caseToolName in CaseToolNames)
        {
            Assert.IsTrue(resolvedGroups.Any(group => group.Claims(caseToolName)), $"The Core preset must keep claiming the case tool '{caseToolName}'.");
        }
    }








    /// <summary>
    ///     The Report Writer preset resolves tool groups that claim no case lifecycle tool.
    /// </summary>
    [TestMethod]
    public void ReportWriterPreset_ResolvedGroups_ClaimNoCaseTool()
    {
        AssertResolvedGroupsClaimNoCaseTool(AgentPreset.ReportWriterAgent);
    }
}