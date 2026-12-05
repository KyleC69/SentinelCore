// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         CaseEngineToolsTests.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

using SentinelCore.CaseFlowEngine.DBEntities;
using SentinelCore.CaseFlowEngine.Lifecycle;
using SentinelCore.Orchestrations.Agents.Core.Tools;





namespace SentinelCore.Tests;





/// <summary>
///     Verifies the case-id contract of the CaseEngine agent tools: case ids are the numeric
///     identifiers returned by <see cref="CaseEngineTools.CreateCase" />, and a malformed id is
///     reported as a recoverable <see cref="ToolResult.Fail" /> instead of an exception that
///     fails the calling agent's turn.
/// </summary>
/// <remarks>
///     <para>
///         The tools are exercised through the real <see cref="CaseFlowEngine" />; the tests never
///         invoke engine operations, so the database is never contacted.
///     </para>
///     <para>
///         Regression guard: before the string case-id contract, these tools declared a
///         <c>Guid</c> parameter no caller could satisfy, and the model's placeholder argument was
///         thrown as a JSON→Guid <c>FormatException</c> inside the agent turn, failing the
///         Report Writer executor and breaking the workflow (SubWorkflowExecutor yielded no transcript).
///     </para>
/// </remarks>
[TestClass]
public sealed class CaseEngineToolsTests
{

    private const string ValidCaseId = "12";





    /// <summary>
    ///     A well-formed numeric case id must be accepted: the insert is a no-op that reports success.
    /// </summary>
    [TestMethod]
    public async Task InsertReport_ValidCaseId_ReturnsSuccessfulNoOpResult()
    {
        CaseEngineTools tools = CreateTools();

        ToolResult result = await tools.InsertReport(ValidCaseId, "Final report text").ConfigureAwait(false);

        Assert.IsTrue(result.Success, $"Expected success but the tool failed: {result.ErrorDetails}");
        Assert.AreEqual("No results", result.Results);
        Assert.IsNull(result.ErrorDetails);
    }



    /// <summary>
    ///     A non-numeric case id — the placeholder text the Report Writer sent in the field — must be
    ///     reported as a recoverable failure with corrective guidance, never thrown.
    /// </summary>
    [TestMethod]
    public async Task InsertReport_MalformedCaseId_ReturnsFailureWithGuidance()
    {
        CaseEngineTools tools = CreateTools();

        ToolResult result = await tools.InsertReport("value1", "Final report text").ConfigureAwait(false);

        Assert.IsFalse(result.Success, "A malformed case id must not be reported as success.");
        StringAssert.Contains(result.ErrorDetails, "value1");
        StringAssert.Contains(result.ErrorDetails, "numeric");
        StringAssert.Contains(result.ErrorDetails, "CreateCase");
    }



    /// <summary>
    ///     A GUID-formatted id must be rejected with guidance: the platform's case ids are numeric,
    ///     and the tool contract must keep saying so even when a caller echoes a GUID.
    /// </summary>
    [TestMethod]
    public async Task InsertReport_GuidFormattedCaseId_ReturnsFailureWithGuidance()
    {
        CaseEngineTools tools = CreateTools();

        ToolResult result = await tools.InsertReport("84a7245c-51df-421b-b075-5a171595464d", "Final report text").ConfigureAwait(false);

        Assert.IsFalse(result.Success, "A GUID-formatted case id must not be reported as success.");
        StringAssert.Contains(result.ErrorDetails, "numeric");
    }



    /// <summary>
    ///     A null case id must be reported as a recoverable failure rather than accepted or thrown.
    /// </summary>
    [TestMethod]
    public async Task InsertReport_NullCaseId_ReturnsFailureWithGuidance()
    {
        CaseEngineTools tools = CreateTools();

        ToolResult result = await tools.InsertReport(null!, "Final report text").ConfigureAwait(false);

        Assert.IsFalse(result.Success, "A null case id must not be reported as success.");
        StringAssert.Contains(result.ErrorDetails, "numeric");
    }



    /// <summary>
    ///     An empty or whitespace-only case id must be reported as a recoverable failure.
    /// </summary>
    [TestMethod]
    public async Task InsertReport_EmptyOrWhitespaceCaseId_ReturnsFailureWithGuidance()
    {
        CaseEngineTools tools = CreateTools();

        foreach (string caseId in new[] { string.Empty, "   " })
        {
            ToolResult result = await tools.InsertReport(caseId, "Final report text").ConfigureAwait(false);

            Assert.IsFalse(result.Success, $"The case id '{caseId}' must not be reported as success.");
            StringAssert.Contains(result.ErrorDetails, "numeric");
        }
    }



    /// <summary>
    ///     A non-positive case id cannot exist (identity ids start at one) and must be rejected.
    /// </summary>
    [TestMethod]
    public async Task InsertReport_NonPositiveCaseId_ReturnsFailureWithGuidance()
    {
        CaseEngineTools tools = CreateTools();

        foreach (string caseId in new[] { "0", "-3" })
        {
            ToolResult result = await tools.InsertReport(caseId, "Final report text").ConfigureAwait(false);

            Assert.IsFalse(result.Success, $"The case id '{caseId}' must not be reported as success.");
            StringAssert.Contains(result.ErrorDetails, "numeric");
        }
    }



    /// <summary>
    ///     Surrounding whitespace around a valid numeric id must be tolerated, matching how models
    ///     echo argument values.
    /// </summary>
    [TestMethod]
    public async Task InsertReport_PaddedValidCaseId_ReturnsSuccessfulNoOpResult()
    {
        CaseEngineTools tools = CreateTools();

        ToolResult result = await tools.InsertReport($" {ValidCaseId} ", "Final report text").ConfigureAwait(false);

        Assert.IsTrue(result.Success, $"Expected success but the tool failed: {result.ErrorDetails}");
        Assert.AreEqual("No results", result.Results);
    }



    /// <summary>
    ///     A well-formed numeric case id must be accepted by the pattern-summary insert too.
    /// </summary>
    [TestMethod]
    public async Task InsertPatternSummaries_ValidCaseId_ReturnsSuccessfulNoOpResult()
    {
        CaseEngineTools tools = CreateTools();

        CaseEngineTools.ReportInfoDto report = new()
        {
            ConclusionSummary = "Inconclusive",
            FindingsSummary = "Findings summary",
            Hypothesis = "Hypothesis"
        };

        ToolResult result = await tools.InsertPatternSummaries(ValidCaseId, report).ConfigureAwait(false);

        Assert.IsTrue(result.Success, $"Expected success but the tool failed: {result.ErrorDetails}");
        Assert.AreEqual("No results", result.Results);
        Assert.IsNull(result.ErrorDetails);
    }



    /// <summary>
    ///     A non-numeric case id must be reported as a recoverable failure by the pattern-summary
    ///     insert, mirroring the report insert's contract.
    /// </summary>
    [TestMethod]
    public async Task InsertPatternSummaries_MalformedCaseId_ReturnsFailureWithGuidance()
    {
        CaseEngineTools tools = CreateTools();

        CaseEngineTools.ReportInfoDto report = new()
        {
            ConclusionSummary = "Inconclusive",
            FindingsSummary = "Findings summary",
            Hypothesis = "Hypothesis"
        };

        ToolResult result = await tools.InsertPatternSummaries("value1", report).ConfigureAwait(false);

        Assert.IsFalse(result.Success, "A malformed case id must not be reported as success.");
        StringAssert.Contains(result.ErrorDetails, "value1");
        StringAssert.Contains(result.ErrorDetails, "numeric");
    }



    /// <summary>
    ///     A null case id must be reported as a recoverable failure by the pattern-summary insert.
    /// </summary>
    [TestMethod]
    public async Task InsertPatternSummaries_NullCaseId_ReturnsFailureWithGuidance()
    {
        CaseEngineTools tools = CreateTools();

        CaseEngineTools.ReportInfoDto report = new()
        {
            ConclusionSummary = "Inconclusive",
            FindingsSummary = "Findings summary",
            Hypothesis = "Hypothesis"
        };

        ToolResult result = await tools.InsertPatternSummaries(null!, report).ConfigureAwait(false);

        Assert.IsFalse(result.Success, "A null case id must not be reported as success.");
        StringAssert.Contains(result.ErrorDetails, "numeric");
    }





    /// <summary>
    ///     Builds the tools over the real engine. The context factory only carries options; the tested
    ///     tool paths never execute engine operations, so no database connection is made.
    /// </summary>
    private static CaseEngineTools CreateTools()
    {
        DbContextOptions<SentinelCoreDBContext> options = new DbContextOptionsBuilder<SentinelCoreDBContext>()
            .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=SentinelCoreToolsTests;Integrated Security=true;")
            .Options;

        return new CaseEngineTools(new SentinelCore.CaseFlowEngine.Lifecycle.CaseFlowEngine(new StaticDbContextFactory(options)));
    }





    /// <summary>
    ///     A minimal <see cref="IDbContextFactory{SentinelCoreDBContext}" /> over prebuilt options,
    ///     standing in for the external database wiring the host normally provides.
    /// </summary>
    private sealed class StaticDbContextFactory(DbContextOptions<SentinelCoreDBContext> options) : IDbContextFactory<SentinelCoreDBContext>
    {
        public SentinelCoreDBContext CreateDbContext()
        {
            return new SentinelCoreDBContext(options);
        }

        public async Task<SentinelCoreDBContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask.ConfigureAwait(false);
            return new SentinelCoreDBContext(options);
        }
    }
}
