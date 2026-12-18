// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         SettingsPage.xaml.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using SentinelCore.UI.ViewModels;




namespace SentinelCore.UI.Views;





/// <summary>
///     Code-behind for the Settings page. Responsibilities are scoped to view-model wiring.
/// </summary>
public sealed partial class SettingsPage
{
    /// <summary>
    ///     Creates the page and binds the provided view-model.
    /// </summary>
    /// <param name="viewModel">The settings view-model.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="viewModel" /> is <c>null</c>.</exception>
    public SettingsPage(SettingsViewModel? viewModel)
    {
        SettingsViewModel vm = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        DataContext = vm;
    }
}