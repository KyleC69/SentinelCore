// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         SchemaScriptCatalogTests.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using RemoteKbSchemaScriptCatalog = SentinelCore.RemoteKb.Persistence.Schema.SchemaScriptCatalog;




namespace SentinelCore.Tests;





/// <summary>
///     Verifies the embedded remote knowledge schema scripts that replace EF migrations.
/// </summary>
/// <remarks>
///     That schema is applied by these scripts at startup, so a script that stops being embedded, loses its
///     numeric ordering, or keeps a <c>GO</c> separator would fail at first launch rather than at build time.
///     These tests move that failure to the test run.
/// </remarks>
[TestClass]
public sealed class SchemaScriptCatalogTests
{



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








    /// <summary>
    ///     The remote knowledge scripts must be embedded, numbered, and free of batch separators the
    ///     ADO.NET provider cannot send.
    /// </summary>
    [TestMethod]
    public void RemoteKbCatalog_IsEmbeddedOrderedAndBatchSafe()
    {
        AssertCatalogIsUsable([.. RemoteKbSchemaScriptCatalog.All.Select(script => (script.Name, script.Batches))]);
    }
}
