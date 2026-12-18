// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         OutputWindowLoggerProvider.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Text;

using Microsoft.Extensions.Logging;




namespace SentinelCore.UI.Services;





/// <summary>
///     <see cref="ILoggerProvider" /> that writes plain-text formatted log entries
///     into the in-application Output window, replacing the console-subsystem
///     logger on the WinExe build. Takes a <see cref="TextWriter" /> so the
///     formatting is testable without WPF.
/// </summary>
public sealed class OutputWindowLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentDictionary<string, OutputWindowLogger> _loggers = new();
    private readonly TextWriter _writer;








    public OutputWindowLoggerProvider(TextWriter writer)
    {
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    }








    public ILogger CreateLogger(string categoryName) =>
            _loggers.GetOrAdd(categoryName, name => new OutputWindowLogger(name, _writer));








    public void Dispose() => _loggers.Clear();








    private static string FormatLevel(LogLevel logLevel) => logLevel switch
    {
            LogLevel.Trace => "TRCE",
            LogLevel.Debug => "DBUG",
            LogLevel.Information => "INFO",
            LogLevel.Warning => "WARN",
            LogLevel.Error => "ERRO",
            LogLevel.Critical => "CRIT",
            LogLevel.None => "NONE",
            _ => "UNKN"
    };








    private sealed class OutputWindowLogger(string categoryName, TextWriter writer) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;


        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;








        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            string? message = formatter(state, exception);
            if (string.IsNullOrEmpty(message) && exception is null)
            {
                return;
            }

            int pos = categoryName.LastIndexOf('.');
            string category = pos >= 0 ? categoryName[(pos + 1)..] : categoryName;

            string line = new StringBuilder().Append(FormatLevel(logLevel)).Append(": ").Append(" [").Append(category).Append("] ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)).Append(":  ").Append(message).AppendLine().ToString();

            writer.WriteLine(line);

            if (exception is not null)
            {
                writer.WriteLine(exception.ToString());
                writer.WriteLine();
            }
        }
    }
}