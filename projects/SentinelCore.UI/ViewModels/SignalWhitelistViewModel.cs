// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         SignalWhitelistViewModel.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using System.Collections.ObjectModel;
using System.Linq;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Microsoft.Extensions.Logging;

using SentinelCore.Contracts.CaseFlow;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.UI.Models;
using SentinelCore.UI.Services;




namespace SentinelCore.UI.ViewModels;





/// <summary>
///     View-model for the Signal Whitelist page.
/// </summary>
/// <remarks>
///     The operator curates the whitelist from signals the platform has already recorded, so an entry always
///     refers to a real observed signal rather than retyped text. Adding an entry silences that signal
///     permanently: it will be logged and audited but never open a case.
/// </remarks>
public sealed partial class SignalWhitelistViewModel : ObservableObject, INavigationAware
{



    /// <summary>
    ///     The previously recorded signals the operator may whitelist.
    /// </summary>
    [ObservableProperty] private ObservableCollection<SignalRow> _recordedSignals = [];

    private readonly IDialogService _dialogService;



    /// <summary>
    ///     The current whitelist entries.
    /// </summary>
    [ObservableProperty] private ObservableCollection<WhitelistEntryItem> _entries = [];

    [ObservableProperty] private string _errorMessage = string.Empty;

    [ObservableProperty] private bool _hasError;

    [ObservableProperty] private bool _isLoading;

    private readonly ILogger<SignalWhitelistViewModel> _logger;

    [ObservableProperty] private string _notes = string.Empty;

    /// <summary>
    ///     The recorded signal selected in the signals grid.
    /// </summary>
    [ObservableProperty] private SignalRow? _selectedSignal;

    /// <summary>
    ///     The whitelist entry selected in the entries grid.
    /// </summary>
    [ObservableProperty] private WhitelistEntryItem? _selectedEntry;

    private readonly IWhitelistAdminService _whitelistService;








    /// <summary>
    ///     Creates a new <see cref="SignalWhitelistViewModel" /> with required dependencies.
    /// </summary>
    /// <param name="whitelistService">The admin service that reads and curates the whitelist.</param>
    /// <param name="dialogService">The dialog service used to confirm removals.</param>
    /// <param name="logger">The logger for this view-model.</param>
    public SignalWhitelistViewModel(IWhitelistAdminService whitelistService, IDialogService dialogService, ILogger<SignalWhitelistViewModel> logger)
    {
        _whitelistService = whitelistService ?? throw new ArgumentNullException(nameof(whitelistService));
        _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }








    public void OnNavigatedFrom()
    {
    }








    public void OnNavigatedTo(object? parameter)
    {
        _ = LoadAsync();
    }








    /// <summary>
    ///     Adds the selected recorded signal to the whitelist.
    /// </summary>
    [RelayCommand]
    private async Task AddToWhitelistAsync()
    {
        if (SelectedSignal is null || Entries.Any(e => e.SignalId == SelectedSignal.Id))
        {
            return;
        }

        IsLoading = true;
        HasError = false;
        ErrorMessage = string.Empty;

        try
        {
            // The whitelist entry is created by the service: the caller supplies only the signal to
            // whitelist and the reason; identity and timestamps are recorded server-side.
            WhitelistEntryItem entry = await _whitelistService.WhitelistSignalAsync(SelectedSignal.Id, Notes);

            Notes = string.Empty;

            _logger.LogInformation("Signal record {SignalId} whitelisted as entry {WhitelistId}.", entry.SignalId, entry.Id);

            await LoadAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to whitelist the selected signal");
            HasError = true;
            ErrorMessage = $"Failed to whitelist the selected signal: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }








    private bool CanAddToWhitelist() => !IsLoading && SelectedSignal is not null && Entries.All(e => e.SignalId != SelectedSignal.Id);






    /// <summary>
    ///     Loads the recorded signals and the whitelist entries.
    /// </summary>
    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;
        HasError = false;
        ErrorMessage = string.Empty;

        try
        {
            IReadOnlyList<Signal> signals = await _whitelistService.GetSignalsAsync();
            IReadOnlyList<WhitelistEntryItem> entries = await _whitelistService.GetEntriesAsync();

            RecordedSignals.Clear();
            foreach (Signal signal in signals)
            {
                RecordedSignals.Add(SignalRow.FromSignal(signal));
            }

            Entries.Clear();
            foreach (WhitelistEntryItem entry in entries)
            {
                Entries.Add(entry);
            }

            _logger.LogTrace("Whitelist loaded — {SignalCount} signals, {EntryCount} entries", RecordedSignals.Count, Entries.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load the signal whitelist");
            HasError = true;
            ErrorMessage = $"Failed to load the whitelist: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
            AddToWhitelistCommand.NotifyCanExecuteChanged();
        }
    }








    partial void OnSelectedSignalChanged(SignalRow? value)
    {
        AddToWhitelistCommand.NotifyCanExecuteChanged();
    }







    partial void OnSelectedEntryChanged(WhitelistEntryItem? value)
    {
        RemoveFromWhitelistCommand.NotifyCanExecuteChanged();
    }








    /// <summary>
    ///     Removes the selected entry from the whitelist after operator confirmation.
    /// </summary>
    [RelayCommand]
    private async Task RemoveFromWhitelistAsync()
    {
        if (SelectedEntry is null)
        {
            return;
        }

        int whitelistId = SelectedEntry.Id;

        bool confirmed = _dialogService.Confirm("Remove from whitelist", "Removing this entry means the signal will open a new investigation the next time it is detected. Continue?", "Remove", true);

        if (!confirmed)
        {
            return;
        }

        IsLoading = true;
        HasError = false;
        ErrorMessage = string.Empty;

        try
        {
            bool removed = await _whitelistService.RemoveAsync(whitelistId);
            _logger.LogInformation("Whitelist entry {WhitelistId} removed: {Removed}.", whitelistId, removed);

            await LoadAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to remove whitelist entry {WhitelistId}", whitelistId);
            HasError = true;
            ErrorMessage = $"Failed to remove the whitelist entry: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }
}
