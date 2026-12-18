// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         NotificationOptions.cs
// Author: Kyle L. Crowder
// Build Num:  121706



namespace SentinelCore.Contracts.Contracts;





/// <summary>
///     Runtime notification settings. These decide what the Operator is told outside the
///     conversation itself: whether progress/status notices are surfaced, and the lowest
///     severity that reaches the UI event stream.
/// </summary>
/// <remarks>
///     Severity filtering never suppresses logging; it only decides whether a message is
///     published to the host event stream. A desktop-notification facility does not exist yet;
///     when one does it subscribes to the same events rather than becoming a second source.
/// </remarks>
public sealed class NotificationOptions
{

    /// <summary>
    ///     The lowest severity published to the host event stream.
    /// </summary>
    public NotificationSeverity MinimumSeverity { get; set; } = NotificationSeverity.Info;

    /// <summary>
    ///     Whether progress/status notices are published to the host event stream.
    /// </summary>
    public bool ShowStatusUpdates { get; set; } = true;
}





/// <summary>
///     The severity of a notice published to the host.
/// </summary>
public enum NotificationSeverity
{

    /// <summary>Informational notices, including progress.</summary>
    Info = 0,

    /// <summary>Warnings that do not stop work.</summary>
    Warning = 1,

    /// <summary>Errors and failures.</summary>
    Error = 2
}