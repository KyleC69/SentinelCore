// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         SchemaScriptCatalogTests.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.CaseFlowEngine.Persistence.Schema;

using RemoteKbSchemaScriptCatalog = SentinelCore.RemoteKb.Persistence.Schema.SchemaScriptCatalog;




namespace SentinelCore.Tests;





/// <summary>
///     Verifies the embedded schema scripts that replaced EF migrations.
/// </summary>
/// <remarks>
///     The schema is applied by these scripts at startup, so a script that stops being embedded, loses its
///     numeric ordering, or keeps a <c>GO</c> separator would fail at first launch rather than at build time.
///     These tests move that failure to the test run.
/// </remarks>
[TestClass]
public sealed class SchemaScriptCatalogTests
{



    /// <summary>
    ///     The case-flow scripts must be embedded, numbered, and free of batch separators the ADO.NET
    ///     provider cannot send.
    /// </summary>
    [TestMethod]
    public void CaseFlowCatalog_IsEmbeddedOrderedAndBatchSafe()
    {
        AssertCatalogIsUsable([.. SchemaScriptCatalog.All.Select(script => (script.Name, script.Batches))]);
    }








    /// <summary>
    ///     The remote knowledge scripts follow the same rules as the case-flow scripts.
    /// </summary>
    [TestMethod]
    public void RemoteKbCatalog_IsEmbeddedOrderedAndBatchSafe()
    {
        AssertCatalogIsUsable([.. RemoteKbSchemaScriptCatalog.All.Select(script => (script.Name, script.Batches))]);
    }








    /// <summary>
    ///     The case-flow catalog must carry the script that keeps the case-to-pattern-memory link optional
    ///     and one-to-one. Without it an existing database keeps the old required shape.
    /// </summary>
    [TestMethod]
    public void CaseFlowCatalog_DeclaresOptionalOneToOnePatternMemoryLink()
    {
        string sql = string.Join(Environment.NewLine, SchemaScriptCatalog.All.Where(script => script.Name.Contains("PatternMemory", StringComparison.OrdinalIgnoreCase)).SelectMany(script => script.Batches));

        Assert.IsFalse(string.IsNullOrWhiteSpace(sql), "No case-flow script mentions the pattern-memory link.");
        StringAssert.Contains(sql, "IS NOT NULL", "The unique index must be filtered so unlinked cases do not collide.");
        StringAssert.Contains(sql, "UNIQUE INDEX", "The link is one-to-one, so the index must be unique.");
        StringAssert.Contains(sql, "int NULL", "The link is optional, so the column must be nullable.");
    }








    private static void AssertCatalogIsUsable(List<(string Name, IReadOnlyList<string> Batches)> scripts)
    {
        Assert.IsNotEmpty(scripts, "No embedded schema scripts were found.");

        CollectionAssert.AreEqual(scripts.OrderBy(script => script.Name, StringComparer.Ordinal).ToList(), scripts, "Schema scripts must run in ordinal file-name order.");

        Assert.IsTrue(scripts[0].Name.StartsWith("00", StringComparison.Ordinal), $"The first script '{scripts[0].Name}' must be numbered so ordering is stable.");

        foreach ((string name, IReadOnlyList<string> batches) in scripts)
        {
            Assert.IsNotEmpty(name, "A schema script has no name.");
            Assert.IsTrue(batches.Count > 0, $"Script '{name}' produced no executable batches.");

            foreach (string batch in batches)
            {
                Assert.IsFalse(batch.Trim().Equals("GO", StringComparison.OrdinalIgnoreCase), $"Script '{name}' leaked a GO separator into a batch.");
                Assert.IsTrue(batch.Length > 0, $"Script '{name}' produced an empty batch.");
            }
        }
    }
}
