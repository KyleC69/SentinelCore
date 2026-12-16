// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         IRuntimeSettingsStore.cs
// Author: Kyle L. Crowder



namespace SentinelCore.Orchestrations.Infrastructure.Settings;





/// <summary>
///     Persistence seam for the runtime settings document.
/// </summary>
/// <remarks>
///     Two adapters justify the seam: the JSON file used by the host, and an in-memory adapter used
///     by tests. There is deliberately no database adapter: settings must load before the Case Flow
///     Engine is reachable, and a database outage must never make settings unreadable.
/// </remarks>
public interface IRuntimeSettingsStore
{

    /// <summary>
    ///     Loads the persisted document.
    /// </summary>
    /// <returns>The document, or <see langword="null" /> when none has been saved or it is unreadable.</returns>
    RuntimeSettingsDocument? LoadDocument();








    /// <summary>
    ///     Persists the document atomically: a temporary file is written and then replaces the
    ///     current one, so a failed write leaves the previous document intact.
    /// </summary>
    /// <param name="document">The document to persist.</param>
    void SaveDocument(RuntimeSettingsDocument document);
}
