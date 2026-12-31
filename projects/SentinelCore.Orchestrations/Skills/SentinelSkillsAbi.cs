// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:      Skills/SentinelSkillsAbi.cs
// Author: Kyle L. Crowder
// Build Num:  121706

using System.Runtime.InteropServices;
using System.Text;





namespace SentinelCore.Orchestrations.Skills;





/// <summary>
///     Port to the skills ABI of the Native AOT SentinelCore.Intelligence binary. One method per
///     export, carrying the ABI's contract unchanged: text crosses the seam as UTF-8, an unknown
///     or unavailable response is <c>null</c> (a normal outcome, never an exception), and the
///     binary's selection policy stays in the binary — this port never filters catalogue content
///     locally.
/// </summary>
/// <remarks>
///     <para>
///         The published <c>SentinelCore.Intelligence.dll</c> is resolved next to the executable
///         by assembly-directory probing. It is loaded by the Windows loader, never referenced as
///         a managed assembly, and it exposes its surface only through these entry points.
///     </para>
/// </remarks>
public interface ISentinelSkillsAbi
{

    /// <summary>
    ///     The raw <c>sci_skills_manifest</c> JSON document; <c>null</c> when the binary is
    ///     unavailable. The caller parses — the JSON shape is the ABI contract.
    /// </summary>
    string? Manifest();





    /// <summary>
    ///     The raw SKILL.md document for one skill id; <c>null</c> for an unknown or empty id —
    ///     an expected outcome, not an error.
    /// </summary>
    string? Content(string skillId);





    /// <summary>
    ///     Submits requested tags to the binary's selection policy and returns the raw
    ///     <c>{"ids":[...]}</c> JSON; <c>null</c> when the binary is unavailable.
    /// </summary>
    string? Select(IEnumerable<string> requestedTags);
}








/// <summary>
///     The LibraryImport surface of SentinelCore.Intelligence. Pointers only — all UTF-8
///     conversion and buffer ownership stays in <see cref="SentinelSkillsAbi" />.
/// </summary>
/// <remarks>
///     Source-generated interop keeps the port trim/AOT friendly and pins the entry-point
///     names to the exports the binary's capability manifest advertises. The SDK pack's
///     import libraries resolve beside the executable; probing is assembly-directory scoped.
/// </remarks>
internal static unsafe partial class SentinelSkillsNative
{





    [LibraryImport("SentinelCore.Intelligence", EntryPoint = "sci_skills_manifest")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    internal static partial byte* SkillsManifest();





    [LibraryImport("SentinelCore.Intelligence", EntryPoint = "sci_skill_content")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    internal static partial byte* SkillContent(byte* id);





    [LibraryImport("SentinelCore.Intelligence", EntryPoint = "sci_skills_select")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    internal static partial byte* SkillsSelect(byte* tagsCsv);





    [LibraryImport("SentinelCore.Intelligence", EntryPoint = "sci_free_buffer")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    internal static partial void FreeBuffer(byte* buffer);
}








/// <summary>
///     The library-backed implementation of <see cref="ISentinelSkillsAbi" />. Decodes each
///     response buffer to managed text and releases it through <c>sci_free_buffer</c> before
///     returning, so no native buffer outlives a call.
/// </summary>
public sealed class SentinelSkillsAbi : ISentinelSkillsAbi
{





    /// <inheritdoc />
    public unsafe string? Manifest()
    {
        return ReadAndRelease(SentinelSkillsNative.SkillsManifest());
    }





    /// <inheritdoc />
    public unsafe string? Content(string skillId)
    {
        byte[] utf8 = Encoding.UTF8.GetBytes(skillId ?? string.Empty);
        fixed (byte* pinned = utf8)
        {
            return ReadAndRelease(SentinelSkillsNative.SkillContent(pinned));
        }
    }





    /// <inheritdoc />
    public unsafe string? Select(IEnumerable<string> requestedTags)
    {
        string csv = string.Join(",", requestedTags ?? []);
        byte[] utf8 = Encoding.UTF8.GetBytes(csv);
        fixed (byte* pinned = utf8)
        {
            return ReadAndRelease(SentinelSkillsNative.SkillsSelect(pinned));
        }
    }





    /// <summary>
    ///     Decodes one export-owned UTF-8 buffer and hands it back to the binary immediately;
    ///     <c>null</c> passes through as the ABI's absent-response signal.
    /// </summary>
    private static unsafe string? ReadAndRelease(byte* buffer)
    {
        if (buffer is null)
        {
            return null;
        }

        string text = Marshal.PtrToStringUTF8((IntPtr)buffer) ?? string.Empty;
        SentinelSkillsNative.FreeBuffer(buffer);
        return text;
    }
}
