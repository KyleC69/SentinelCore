// Solution: SentinelCore
// Project:   SentinelCore.CaseFlowEngine
// File:         SchemaScriptCatalog.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using System.Reflection;
using System.Text;




namespace SentinelCore.CaseFlowEngine.Persistence.Schema;





/// <summary>
///     One embedded schema script and the batches it is executed in.
/// </summary>
/// <param name="Name">The file name of the script, which also fixes its execution order.</param>
/// <param name="Batches">The script split on <c>GO</c> separators, ready to be sent one at a time.</param>
internal sealed record SchemaScript(string Name, IReadOnlyList<string> Batches);





/// <summary>
///     Loads the embedded SQL scripts that define the case-flow database shape.
/// </summary>
/// <remarks>
///     The scripts are the migration replacement: they live beside the stores as embedded resources so a
///     deployed build always carries the shape it expects, and they run in ordinal file-name order, which is
///     why the files are numbered. Loading happens once and is cached — the bytes never change at runtime.
/// </remarks>
internal static class SchemaScriptCatalog
{
    private const string ResourceMarker = ".Persistence.Schema.Scripts.";

    private static readonly Lazy<IReadOnlyList<SchemaScript>> CachedScripts = new(Load);



    /// <summary>
    ///     Gets every embedded schema script, ordered by file name.
    /// </summary>
    internal static IReadOnlyList<SchemaScript> All
    {
        get => CachedScripts.Value;
    }








    private static void Flush(StringBuilder current, List<string> batches)
    {
        string batch = current.ToString().Trim();
        current.Clear();

        if (batch.Length > 0)
        {
            batches.Add(batch);
        }
    }








    private static IReadOnlyList<SchemaScript> Load()
    {
        Assembly assembly = typeof(SchemaScriptCatalog).Assembly;

        List<SchemaScript> scripts = [];

        foreach (string resource in assembly.GetManifestResourceNames())
        {
            if (!resource.Contains(ResourceMarker, StringComparison.Ordinal) || !resource.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            using Stream? stream = assembly.GetManifestResourceStream(resource);
            if (stream is null)
            {
                continue;
            }

            using StreamReader reader = new(stream);
            scripts.Add(new(resource[(resource.LastIndexOf(ResourceMarker, StringComparison.Ordinal) + ResourceMarker.Length)..], SplitBatches(reader.ReadToEnd())));
        }

        scripts.Sort(static (left, right) => string.CompareOrdinal(left.Name, right.Name));

        return scripts;
    }








    /// <summary>
    ///     Splits a script on <c>GO</c> batch separators, which SQL Server tooling understands but the
    ///     ADO.NET provider does not.
    /// </summary>
    /// <param name="script">The full script text.</param>
    /// <returns>The non-empty batches, in script order.</returns>
    private static IReadOnlyList<string> SplitBatches(string script)
    {
        List<string> batches = [];
        StringBuilder current = new();

        foreach (string line in script.Split('\n'))
        {
            if (line.Trim().Equals("GO", StringComparison.OrdinalIgnoreCase))
            {
                Flush(current, batches);
                continue;
            }

            current.Append(line).Append('\n');
        }

        Flush(current, batches);

        return batches;
    }
}