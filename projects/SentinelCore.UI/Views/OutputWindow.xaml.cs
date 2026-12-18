// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         OutputWindow.xaml.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using System.Windows;




namespace SentinelCore.UI.Views;





/// <summary>
///     In-application replacement for the auto-activated console window of the
///     Exe build. Receives forwarded Console.Out / Console.Error writes, formatted
///     log entries, and tracer exports for development diagnostics.
/// </summary>
public partial class OutputWindow : Window
{
    // Long-running development sessions must not grow the text buffer without
    // bound; once this cap is exceeded the oldest half is trimmed.
    private const int MaxBufferLength = 1_000_000;








    public OutputWindow()
    {
        InitializeComponent();
    }








    /// <summary>
    ///     Appends raw console text to the output pane. Must be invoked on the
    ///     dispatcher thread; writers marshal onto it.
    /// </summary>
    public void Append(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        if (OutputTextBox.Text.Length + text.Length > MaxBufferLength)
        {
            string combined = OutputTextBox.Text + text;
            int cut = combined.Length / 2;
            int newline = combined.IndexOf('\n', cut);
            if (newline >= 0)
            {
                cut = newline + 1;
            }

            OutputTextBox.Text = combined[cut..];
        }
        else
        {
            OutputTextBox.AppendText(text);
        }

        OutputTextBox.CaretIndex = OutputTextBox.Text.Length;
        OutputTextBox.ScrollToEnd();
    }








    private void OnClearClicked(object sender, RoutedEventArgs e)
    {
        OutputTextBox.Clear();
    }
}