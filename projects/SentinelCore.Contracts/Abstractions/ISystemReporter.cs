// Solution: SentinelCore
// Project:   SentinelCore.Contracts
// File:         ISystemReporter.cs
// Author: Kyle L. Crowder
// Build Num:  112518



using System.Runtime.CompilerServices;




namespace SentinelCore.Contracts.Abstractions;





/// <summary>
///     Reports errors through logging and the SentinelCore event hub.
/// </summary>
public interface ISystemReporter
{
    /// <summary>
    ///     Logs a debug-level message through the logging pipeline.
    /// </summary>
    /// <param name="message">The debug message to log.</param>
    void ReportDebug(string message,
            [CallerMemberName] string memberName = "",
            [CallerFilePath] string filePath = "",
            [CallerLineNumber] int lineNumber = 0);








    /// <summary>
    ///     Reports an error to the logging pipeline and the host UI event stream.
    /// </summary>
    /// <param name="message">An optional descriptive message.</param>
    /// <param name="ex">The exception that occurred.</param>
    void ReportError(string message, Exception? ex = null,
            [CallerMemberName] string memberName = "",
            [CallerFilePath] string filePath = "",
            [CallerLineNumber] int lineNumber = 0);








    /// <summary>
    ///     Reports an informational message to the logging pipeline and the host UI event stream.
    /// </summary>
    /// <param name="message">The informational message.</param>
    void ReportInfo(string message,
            [CallerMemberName] string memberName = "",
            [CallerFilePath] string filePath = "",
            [CallerLineNumber] int lineNumber = 0);








    /// <summary>
    ///     Reports a warning to the logging pipeline and the host UI event stream.
    /// </summary>
    /// <param name="message">The warning message.</param>
    /// <param name="ex">An optional exception associated with the warning.</param>
    void ReportWarning(string message, Exception? ex = null,
            [CallerMemberName] string memberName = "",
            [CallerFilePath] string filePath = "",
            [CallerLineNumber] int lineNumber = 0);
}
