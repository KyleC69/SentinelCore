// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         SystemReporter.cs
// Author: Kyle L. Crowder
// Build Num:  121201



using System.Runtime.CompilerServices;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SentinelCore.Contracts.Contracts;
using SentinelCore.Contracts.Events;




namespace SentinelCore.Contracts.Abstractions;





/// <summary>
///     Default implementation of <see cref="ISystemReporter" />.
///     Class is used to aggregate output from SentinelCore and distribute it to listeners, in what ever form the
///     implementer
///     has configured, Event system, ILoggers, file etc.
/// </summary>
public sealed class SystemReporter : ISystemReporter
{
    private ILogger _logger;
    private readonly IOptionsMonitor<NotificationOptions>? _notifications;
    private ISentinelCoreEvents _publisher;








    /// <summary>
    ///     Initializes a new instance of the <see cref="SystemReporter" /> class.
    /// </summary>
    /// <param name="factory">The logger factory.</param>
    /// <param name="publisher">The SentinelCore event hub.</param>
    /// <param name="notifications">
    ///     Optional notification settings. When supplied, they decide which notices reach the host
    ///     event stream; logging is never filtered by them.
    /// </param>
    public SystemReporter(ILoggerFactory factory, ISentinelCoreEvents publisher, IOptionsMonitor<NotificationOptions>? notifications = null)
    {
        ArgumentNullException.ThrowIfNull(factory);

        _logger = factory.CreateLogger("SystemReporter");
        _publisher = publisher ?? throw new ArgumentException(nameof(publisher));
        _notifications = notifications;
    }








    /// <summary>
    ///     Gets a value indicating whether a notice of the given severity should reach the host.
    /// </summary>
    private bool ShouldPublish(NotificationSeverity severity)
    {
        NotificationOptions options = _notifications?.CurrentValue ?? new NotificationOptions();

        return severity >= options.MinimumSeverity;
    }








    /// <summary>
    ///     Logs a debug-level message through the logging pipeline as long as LogLevel debug is enabled.
    ///     NOTE: LogLevel filter applies to SentinelCore events also.
    /// </summary>
    /// <param name="message">The debug message to log.</param>
    /// <param name="memberName">The calling member that produced the report.</param>
    /// <param name="filePath">The source file that produced the report.</param>
    /// <param name="lineNumber">The source line that produced the report.</param>
    public void ReportDebug(string message, [CallerMemberName] string memberName = "", [CallerFilePath] string filePath = "", [CallerLineNumber] int lineNumber = 0)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (!_logger.IsEnabled(LogLevel.Debug))
        {
            return;

        }

        _logger.LogDebug("{Message}{Origin}", message, FormatOrigin(memberName, filePath, lineNumber));
        _publisher.RaiseSentinelOutputEvent(new("System", message, ActivityType.System, memberName, filePath, lineNumber));
    }








    /// <summary>
    ///     Reports an error to the logging pipeline and the host UI event stream.
    /// </summary>
    /// <param name="message">A descriptive message.</param>
    /// <param name="ex">The exception that occurred.</param>
    /// <param name="memberName">The calling member that produced the report.</param>
    /// <param name="filePath">The source file that produced the report.</param>
    /// <param name="lineNumber">The source line that produced the report.</param>
    public void ReportError(string? message, Exception? ex = null, [CallerMemberName] string memberName = "", [CallerFilePath] string filePath = "", [CallerLineNumber] int lineNumber = 0)
    {
        if (!_logger.IsEnabled(LogLevel.Error))
        {
            return;

        }

        string finalMessage = message ?? ex?.Message ?? "An unspecified error occurred.";
        _logger.LogError(ex, "{Message}{Origin}", finalMessage, FormatOrigin(memberName, filePath, lineNumber));
        _publisher.RaiseError(finalMessage, ex ?? new Exception(finalMessage));
    }








    /// <summary>
    ///     Reports an informational message to the logging pipeline and the host UI event stream.
    /// </summary>
    /// <param name="message">The informational message.</param>
    /// <param name="memberName">The calling member that produced the report.</param>
    /// <param name="filePath">The source file that produced the report.</param>
    /// <param name="lineNumber">The source line that produced the report.</param>
    public void ReportInfo(string message, [CallerMemberName] string memberName = "", [CallerFilePath] string filePath = "", [CallerLineNumber] int lineNumber = 0)
    {
        if (!_logger.IsEnabled(LogLevel.Information))
        {
            return;
        }

        _logger.LogInformation("{Message}{Origin}", message, FormatOrigin(memberName, filePath, lineNumber));

        if (ShouldPublish(NotificationSeverity.Info))
        {
            _publisher.RaiseSentinelOutputEvent(new("System", message, ActivityType.System, memberName, filePath, lineNumber));
        }
    }








    /// <summary>
    ///     Reports a warning to the logging pipeline and the host UI event stream.
    /// </summary>
    /// <param name="message">The warning message.</param>
    /// <param name="ex">An optional exception associated with the warning.</param>
    /// <param name="memberName">The calling member that produced the report.</param>
    /// <param name="filePath">The source file that produced the report.</param>
    /// <param name="lineNumber">The source line that produced the report.</param>
    public void ReportWarning(string message, Exception? ex = null, [CallerMemberName] string memberName = "", [CallerFilePath] string filePath = "", [CallerLineNumber] int lineNumber = 0)
    {
        if (!_logger.IsEnabled(LogLevel.Warning))
        {
            return;
        }

        _logger.LogWarning(ex, "{Message}{Origin}", message, FormatOrigin(memberName, filePath, lineNumber));

        if (ShouldPublish(NotificationSeverity.Warning))
        {
            _publisher.RaiseSentinelOutputEvent(new("System", message, ActivityType.System, memberName, filePath, lineNumber));
        }
    }








    /// <summary>
    ///     Formats caller provenance as a compact origin suffix for log output,
    ///     or an empty string when caller information was not supplied.
    /// </summary>
    private static string FormatOrigin(string memberName, string filePath, int lineNumber)
    {
        if (string.IsNullOrWhiteSpace(memberName) && string.IsNullOrWhiteSpace(filePath))
        {
            return string.Empty;
        }

        return $" ({memberName} @ {filePath}:{lineNumber})";
    }








    /// <summary>
    ///     Raises a sentinel status event containing the specified message.
    /// </summary>
    /// <param name="message">The message to include in the sentinel status event.</param>
    public void StatusUpdate(string message)
    {
        ArgumentNullException.ThrowIfNull(message);

        NotificationOptions options = _notifications?.CurrentValue ?? new NotificationOptions();

        if (!options.ShowStatusUpdates || !ShouldPublish(NotificationSeverity.Info))
        {
            return;
        }

        _publisher.RaiseSentinelStatusEvent(new("System", message, ActivityType.System, "", "", 0));
    }
}
