// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         SignalWhitelistViewModel.cs
// Author: Kyle L. Crowder
// Build Num:  112518



using System.Collections.ObjectModel;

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
    private readonly IDialogService _dialogService;

    [ObservableProperty] private string _errorMessage = string.Empty;

    [ObservableProperty] private bool _hasError;

    [ObservableProperty] private bool _isLoading;

    private readonly ILogger<SignalWhitelistViewModel> _logger;

    [ObservableProperty] private string _notes = string.Empty;

    private readonly IWhitelistAdminService _whitelistService;

    [ObservableProperty] private SignalRow? _selectedRow;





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





    /// <summary>
    ///     The previously recorded signals the operator may whitelist.
    /// </summary>
    [ObservableProperty] private ObservableCollection<SignalRow> _candidates = [];





    /// <summary>
    ///     The current whitelist entries.
    /// </summary>
    [ObservableProperty] private ObservableCollection<SignalRow> _entries = [];





    public void OnNavigatedFrom()
    {
    }





    public void OnNavigatedTo(object? parameter)
    {
        _ = LoadAsync();
    }





    /// <summary>
    ///     Adds the selected candidate signal to the whitelist.
    /// </summary>
    [RelayCommand]
    private async Task AddToWhitelistAsync()
    {
        if (SelectedRow is null || SelectedRow.IsWhitelisted)
        {
            return;
        }

        IsLoading = true;
        HasError = false;
        ErrorMessage = string.Empty;

        try
        {
            WhitelistCandidate candidate = new()
            {
                    SignalEntityId = SelectedRow.SignalEntityId,
                    SignalId = SelectedRow.SignalId,
                    SignalText = SelectedRow.SignalText,
                    Source = SelectedRow.Source,
                    FirstSeen = SelectedRow.FirstSeen,
                    IsWhitelisted = false
            };

            SignalWhitelistEntry entry = await _whitelistService.WhitelistSignalAsync(candidate, Notes);

            SelectedRow.IsWhitelisted = true;
            Notes = string.Empty;

            _logger.LogInformation("Signal {SignalId} whitelisted as entry {WhitelistId}.", candidate.SignalEntityId, entry.SignalWhitelistId);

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





    private bool CanAddToWhitelist() => !IsLoading && SelectedRow is { IsWhitelisted: false };





    /// <summary>
    ///     Reloads the candidate and entry lists from the store.
    /// </summary>
    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;
        HasError = false;
        ErrorMessage = string.Empty;

        try
        {
            IReadOnlyList<WhitelistCandidate> candidates = await _whitelistService.GetCandidatesAsync();
            IReadOnlyList<SignalWhitelistEntry> entries = await _whitelistService.GetEntriesAsync();

            Candidates.Clear();
            foreach (WhitelistCandidate candidate in candidates)
            {
                Candidates.Add(SignalRow.FromCandidate(candidate));
            }

            Entries.Clear();
            foreach (SignalWhitelistEntry entry in entries)
            {
                Entries.Add(SignalRow.FromEntry(entry));
            }

            _logger.LogTrace("Whitelist loaded — {CandidateCount} candidates, {EntryCount} entries", Candidates.Count, Entries.Count);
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





    /// <summary>
    ///     Removes the selected entry from the whitelist after operator confirmation.
    /// </summary>
    [RelayCommand]
    private async Task RemoveFromWhitelistAsync()
    {
        if (SelectedRow?.SignalWhitelistId is not int whitelistId)
        {
            return;
        }

        bool confirmed = _dialogService.Confirm(
                "Remove from whitelist",
                "Removing this entry means the signal will open a new investigation the next time it is detected. Continue?",
                "Remove",
                true);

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





    partial void OnSelectedRowChanged(SignalRow? value)
    {
        AddToWhitelistCommand.NotifyCanExecuteChanged();
        RemoveFromWhitelistCommand.NotifyCanExecuteChanged();
    }
}
