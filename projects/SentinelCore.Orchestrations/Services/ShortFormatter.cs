using System;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;





public sealed class ShortLevelFormatter : ConsoleFormatter
{
    public ShortLevelFormatter() : base("ShortLevel")
    {
    }

    public override void Write<TState>(
            in LogEntry<TState> logEntry,
            IExternalScopeProvider? scopeProvider,
            TextWriter textWriter)
    {
        string level = logEntry.LogLevel switch
        {
                LogLevel.Trace => "TRCE",
                LogLevel.Debug => "DBUG",
                LogLevel.Information => "INFO",
                LogLevel.Warning => "WARN",
                LogLevel.Error => "ERRO",
                LogLevel.Critical => "CRIT",
                _ => "UNKN"
        };

        string message = logEntry.Formatter(logEntry.State, logEntry.Exception);

        textWriter.WriteLine(
                $"[{DateTime.Now:HH:mm:ss}] [{level}] {message}");
    }
}
