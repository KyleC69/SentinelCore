// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         FileLoggerServiceStore.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using System.IO;
using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;




namespace SentinelCore.UI.Services;





internal sealed class FileLoggerServiceStore : ILogger
{
    private readonly string _category;
    private const int PendingMaxChars = 8_000_000;

    private const int PendingMaxEntries = 2_000;



    private static readonly Lock Lock = new();

    private static readonly string LogFilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SentinelCore", $"SentinelCore_{DateTime.Now:yyyyMMdd_HHmmss}.log");

    // Entries are held here only while the log file cannot be written, and are drained,
    // oldest first, as soon as writing is possible again.
    private static readonly Queue<string> Pending = new();
    private static int PendingChars;

    // A recovery timer keeps trying while the file is unreachable, so buffered
    // entries resume writing even when nothing new is emitted.
    private static readonly TimeSpan RecoveryInterval = TimeSpan.FromSeconds(1);
    private static Timer? RecoveryTimer;








    public FileLoggerServiceStore(string categoryName)
    {
        // The logger factory always supplies a category name; the guard keeps the invariant explicit.
        _category = categoryName ?? throw new ArgumentNullException(nameof(categoryName));
    }








    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;


    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;








    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel))
            return;

        bool isAI = _category.Contains("AI", StringComparison.OrdinalIgnoreCase);
        string text;

        if (isAI && state is IDictionary<string, object> dict)
        {
            // Check for GetStreamingResponseAsync update using KVPs in the state
            if (dict.TryGetValue("Method", out object? methodObj) && methodObj is string method && method.Equals("GetStreamingResponseAsync", StringComparison.OrdinalIgnoreCase) && dict.TryGetValue("IsUpdate", out object? isUpdateObj) && isUpdateObj is bool isUpdate && isUpdate)
            {
                return; // Skip logging this update
            }

            // Serialize the dictionary to JSON
            try
            {
                string json = JsonSerializer.Serialize(dict);
                try
                {
                    // Try to parse as JSON and re-serialize with indentation
                    using JsonDocument doc = JsonDocument.Parse(json);
                    text = JsonSerializer.Serialize(doc.RootElement, new JsonSerializerOptions { WriteIndented = true });
                }
                catch (JsonException)
                {
                    // If not valid JSON, use the serialized string
                    text = json;
                }
            }
            catch (Exception)
            {
                // Fall back to formatter if serialization fails
                text = formatter(state, exception);
            }
        }
        else
        {
            // For non-AI logs or when state is not a dictionary, use the formatter
            text = formatter(state, exception);
        }

        // Apply common formatting for AI logs (replace escape sequences)
        if (isAI)
        {
            text = text.Replace("\\r\\n", Environment.NewLine);
            text = text.Replace("\\n", Environment.NewLine);
            text = text.Replace("\\r", Environment.NewLine);
        }

        WriteLog(logLevel, text);
    }








    // Writes one line to the log file, opened, written, and closed per entry: each entry
    // reaches the file the moment it is emitted, and no long-lived handle blocks readers.
    private static void AppendLine(string line)
    {
        string? directory = Path.GetDirectoryName(LogFilePath);
        if (directory is not null)
        {
            Directory.CreateDirectory(directory); // no-op when it already exists
        }

        File.AppendAllText(LogFilePath, line + Environment.NewLine);
    }








    private static void Buffer(string line)
    {
        Pending.Enqueue(line);
        PendingChars += line.Length;

        while (Pending.Count > PendingMaxEntries || PendingChars > PendingMaxChars)
        {
            PendingChars -= Pending.Dequeue().Length; // drop the oldest entries when the buffer saturates
        }

        EnsureRecoveryTimer();
    }








    public static void Dispose()
    {
        lock (Lock)
        {
            StopRecoveryTimer();

            // A shutdown flush is best effort: backlog whose file is still unreachable
            // is dropped rather than held by a closing process.
            try
            {
                while (Pending.Count > 0)
                {
                    string line = Pending.Peek();
                    AppendLine(line);
                    Pending.Dequeue();
                    PendingChars -= line.Length;
                }
            }
            catch (Exception)
            {
                // Best effort shutdown flush; whatever could not be written is dropped.
            }

            Pending.Clear();
            PendingChars = 0;
        }
    }








    private static void EnsureRecoveryTimer()
    {
        RecoveryTimer ??= new Timer(_ => TryRecoverFromBuffer(), null, RecoveryInterval, RecoveryInterval);
    }








    // Method formats a json string to be more human-readable with indentation and line breaks.
    //Helper made for formatting json data properties that are attached to parent objects
    private string PrettyJson(string json)
    {
        // If the input is not a JSON string, just return it as-is.
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            return JsonSerializer.Serialize(doc.RootElement, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (JsonException)
        {
            // Not valid JSON, return the original string.
            return json;
        }
    }








    private static void StopRecoveryTimer()
    {
        Timer? timer = RecoveryTimer;
        RecoveryTimer = null;
        timer?.Dispose();
    }








    // Timer tick: resume writing the backlog as soon as the log file is reachable again.
    private static void TryRecoverFromBuffer()
    {
        lock (Lock)
        {
            if (Pending.Count == 0)
            {
                StopRecoveryTimer();
                return;
            }

            try
            {
                // One pass over what is buffered now so a file that stays unreachable
                // cannot turn the tick into an endless drain.
                int attempts = Pending.Count;
                while (attempts-- > 0 && Pending.Count > 0)
                {
                    string line = Pending.Peek();
                    AppendLine(line);
                    Pending.Dequeue();
                    PendingChars -= line.Length;
                }

                if (Pending.Count == 0)
                {
                    StopRecoveryTimer();
                }
            }
            catch (Exception)
            {
                // Still unreachable; the next tick retries.
            }
        }
    }








    private void WriteLog(LogLevel logLevel, string message)
    {
        // Stamped at emission so entries buffered during an outage keep their original time.
        string line = $"{_category}]> {DateTime.Now:yyyy-MM-dd HH:mm:ss} [{logLevel}] {message}";

        lock (Lock)
        {
            try
            {
                // Entries held while the file was unavailable precede the new entry.
                while (Pending.Count > 0)
                {
                    string pendingLine = Pending.Peek();
                    AppendLine(pendingLine);
                    Pending.Dequeue();
                    PendingChars -= pendingLine.Length;
                }

                AppendLine(line); // written the moment it is emitted
                StopRecoveryTimer();
            }
            catch (Exception)
            {
                Buffer(line); // parked behind any backlog not yet written, preserving order
            }
        }
    }
}





internal sealed class FileLoggerProvider : ILoggerProvider
{



    public ILogger CreateLogger(string categoryName)
    {
        return new FileLoggerServiceStore(categoryName);
    }








    public void Dispose()
    {
        FileLoggerServiceStore.Dispose();
    }
}





public static class FileLoggerExtensions
{
    public static ILoggingBuilder AddFileLogger(this ILoggingBuilder builder)
    {
        builder.Services.AddSingleton<ILoggerProvider, FileLoggerProvider>();
        return builder;
    }
}