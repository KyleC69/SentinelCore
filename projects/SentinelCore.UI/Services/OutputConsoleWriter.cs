// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         OutputConsoleWriter.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using System.IO;
using System.Text;

using SentinelCore.UI.Views;




namespace SentinelCore.UI.Services;





/// <summary>
///     <see cref="TextWriter" /> that forwards writes into the in-application
///     <see cref="OutputWindow" />. Installed over Console.Out / Console.Error
///     before the host is built so that first-touch console initialization binds
///     to this writer instead of probing the raw process stdout handle.
/// </summary>
public sealed class OutputConsoleWriter : TextWriter
{
    private bool _flushScheduled;
    private readonly object _lock = new();
    private readonly OutputWindow _outputWindow;
    private readonly StringBuilder _pending = new();








    public OutputConsoleWriter(OutputWindow outputWindow)
    {
        _outputWindow = outputWindow ?? throw new ArgumentNullException(nameof(outputWindow));
    }








    public override Encoding Encoding
    {
        get => Encoding.UTF8;
    }


    public override void Write(char value) => Append(value.ToString());


    public override void Write(string? value) => Append(value ?? string.Empty);








    public override void Write(char[]? buffer, int index, int count) =>
            Append(new string(buffer!, index, count));








    public override void WriteLine() => Append(Environment.NewLine);








    public override void WriteLine(string? value) =>
            Append((value ?? string.Empty) + Environment.NewLine);








    // Coalesces bursts of writes into a single dispatcher callback: every write
    // buffers under a lock, and only the first write of a burst schedules the flush.
    private void Append(string text)
    {
        if (text.Length == 0)
        {
            return;
        }

        bool scheduleFlush;
        lock (_lock)
        {
            _pending.Append(text);
            scheduleFlush = !_flushScheduled;
            _flushScheduled = true;
        }

        if (scheduleFlush)
        {
            _outputWindow.Dispatcher.BeginInvoke(FlushPending);
        }
    }








    private void FlushPending()
    {
        string text;
        lock (_lock)
        {
            text = _pending.ToString();
            _pending.Clear();
            _flushScheduled = false;
        }

        _outputWindow.Append(text);
    }
}