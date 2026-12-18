// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         SettingsSaveResult.cs
// Author: Kyle L. Crowder
// Build Num:  121706



namespace SentinelCore.Orchestrations.Infrastructure.Settings;





/// <summary>
///     The outcome of saving the runtime settings document.
/// </summary>
/// <param name="Status">What happened.</param>
/// <param name="Failures">
///     Every validation failure or the persistence error. Empty when <paramref name="Status" /> is
///     <see cref="SettingsSaveStatus.Applied" />.
/// </param>
public sealed record SettingsSaveResult(SettingsSaveStatus Status, IReadOnlyList<string> Failures)
{

    /// <summary>
    ///     Gets a value indicating whether the document was validated, written, and applied.
    /// </summary>
    public bool IsSuccess
    {
        get => Status == SettingsSaveStatus.Applied;
    }








    /// <summary>Creates an applied result.</summary>
    public static SettingsSaveResult Applied() => new(SettingsSaveStatus.Applied, []);








    /// <summary>Creates a result for a write that failed.</summary>
    /// <param name="message">The persistence error, for display.</param>
    public static SettingsSaveResult Failed(string message) => new(SettingsSaveStatus.PersistFailed, [message]);








    /// <summary>Creates a result carrying every validation failure.</summary>
    /// <param name="failures">The failures, all of them, never only the first.</param>
    public static SettingsSaveResult Rejected(IReadOnlyList<string> failures) => new(SettingsSaveStatus.ValidationFailed, failures);
}





/// <summary>
///     What happened when the runtime settings document was saved.
/// </summary>
public enum SettingsSaveStatus
{

    /// <summary>Validated, written, and visible to consumers.</summary>
    Applied,

    /// <summary>Rejected by validation; nothing was written and the previous values remain in force.</summary>
    ValidationFailed,

    /// <summary>The write failed; the previous values remain in force.</summary>
    PersistFailed
}