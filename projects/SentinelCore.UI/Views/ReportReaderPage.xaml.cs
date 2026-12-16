// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         ReportReaderPage.xaml.cs
// Author: Kyle L. Crowder
// Build Num:  121526



using SentinelCore.UI.ViewModels;





namespace SentinelCore.UI.Views;





/// <summary>
///     The Report Reader page: searches stored cases on the left and renders the selected case's
///     stored report as markdown on the right.
/// </summary>
public sealed partial class ReportReaderPage
{

    /// <summary>
    ///     Creates the page and binds the provided view-model.
    /// </summary>
    /// <param name="viewModel">The report reader view-model.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="viewModel" /> is <see langword="null" />.</exception>
    public ReportReaderPage(ReportReaderViewModel? viewModel)
    {
        ReportReaderViewModel vm = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        DataContext = vm;
    }
}
