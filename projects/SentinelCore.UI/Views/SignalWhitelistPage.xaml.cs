// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         SignalWhitelistPage.xaml.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.UI.ViewModels;




namespace SentinelCore.UI.Views;





/// <summary>
///     Code-behind for the Signal Whitelist page.
///     Responsibilities scoped to this file: ViewModel wiring.
/// </summary>
public sealed partial class SignalWhitelistPage
{
    private readonly SignalWhitelistViewModel _viewModel;








    /// <summary>
    ///     Creates the page and binds it to its view-model.
    /// </summary>
    /// <param name="viewModel">The view-model resolved from the container.</param>
    public SignalWhitelistPage(SignalWhitelistViewModel viewModel)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        DataContext = _viewModel;
    }
}