// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         ReportReaderViewModel.cs
// Author: Kyle L. Crowder
// Build Num:  121526



using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Microsoft.Extensions.Logging;

using SentinelCore.CaseFlowEngine.Contracts;
using SentinelCore.UI.Models;
using SentinelCore.UI.Services;





namespace SentinelCore.UI.ViewModels;





/// <summary>
///     View-model for the Report Reader page. The left pane searches stored cases — with no filters
///     applied, every case is listed — and the right pane renders the selected case's stored report.
/// </summary>
/// <remarks>
///     Reports are read from the case data gateway and displayed exactly as persisted: this view-model
///     never rewrites report content, since the stored text is already markdown and any normalization
///     would misrepresent the record. Out-of-order completion of overlapping loads is discarded through
///     monotonically increasing load tokens.
/// </remarks>
public sealed partial class ReportReaderViewModel : ObservableObject, INavigationAware
{

    [ObservableProperty] private ObservableCollection<CaseReportRow> _cases = [];

    [ObservableProperty] private string _emptyReportHeading = string.Empty;

    [ObservableProperty] private string _emptyReportMessage = "Select a case on the left to read its report.";

    [ObservableProperty] private string _errorMessage = string.Empty;

    [ObservableProperty] private bool _hasError;

    [ObservableProperty] private bool _isLoading;

    private readonly ICaseDataGateway _caseDataGateway;

    private readonly ILogger<ReportReaderViewModel> _logger;

    /// <summary>
    ///     Token of the newest issued case-list load; completions of older loads are discarded.
    /// </summary>
    private int _listLoadToken;

    [ObservableProperty] private CaseReportRow? _selectedCase;

    [ObservableProperty] private string _searchText = string.Empty;

    [ObservableProperty] private string _caseNumberText = string.Empty;

    /// <summary>
    ///     Token of the newest issued report load; completions of older loads are discarded.
    /// </summary>
    private int _reportLoadToken;

    [ObservableProperty] private string _reportMarkdown = string.Empty;

    [ObservableProperty] private bool _hasReport;








    /// <summary>
    ///     Creates the report reader view-model with its required dependencies.
    /// </summary>
    /// <param name="caseDataGateway">The case data gateway for reading case summaries and reports.</param>
    /// <param name="logger">The logger for this view-model.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="caseDataGateway" /> or <paramref name="logger" /> is <see langword="null" />.</exception>
    public ReportReaderViewModel(ICaseDataGateway caseDataGateway, ILogger<ReportReaderViewModel> logger)
    {
        _caseDataGateway = caseDataGateway ?? throw new ArgumentNullException(nameof(caseDataGateway));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }










    public void OnNavigatedFrom()
    {
    }





    /// <summary>
    ///     Enters the page with no filters and lists every case, per the report reader contract.
    /// </summary>
    /// <param name="parameter">Unused; the page carries no navigation parameters.</param>
    public void OnNavigatedTo(object? parameter)
    {
        SearchText = string.Empty;
        CaseNumberText = string.Empty;
        SelectedCase = null;
        _ = LoadCasesAsync();
    }






    /// <summary>
    ///     Applies the current filters to the case list; with neither filter present every case is listed.
    /// </summary>
    [RelayCommand]
    private Task SearchAsync() => LoadCasesAsync();





    /// <summary>
    ///     Clears the filters and lists every case.
    /// </summary>
    [RelayCommand]
    private async Task ClearSearchAsync()
    {
        SearchText = string.Empty;
        CaseNumberText = string.Empty;
        await LoadCasesAsync().ConfigureAwait(true);
    }










    /// <summary>
    ///     Loads the case list from the gateway under the current filters, discarding stale completions.
    /// </summary>
    private async Task LoadCasesAsync()
    {
        int token = ++_listLoadToken;

        IsLoading = true;
        HasError = false;
        ErrorMessage = string.Empty;

        try
        {
            IReadOnlyList<CaseReportSummary> summaries = await _caseDataGateway
                    .SearchCaseReportsAsync(string.IsNullOrWhiteSpace(SearchText) ? null : SearchText, string.IsNullOrWhiteSpace(CaseNumberText) ? null : CaseNumberText)
                    .ConfigureAwait(true);

            if (token != _listLoadToken)
            {
                return;
            }

            Cases.Clear();
            foreach (CaseReportSummary summary in summaries)
            {
                Cases.Add(CaseReportRow.FromSummary(summary));
            }

            _logger.LogTrace("Report reader listed {Count} case(s)", Cases.Count);
        }
        catch (Exception ex)
        {
            if (token != _listLoadToken)
            {
                return;
            }

            _logger.LogError(ex, "Failed to list cases for the report reader");
            HasError = true;
            ErrorMessage = $"Failed to load cases: {ex.Message}";
        }
        finally
        {
            if (token == _listLoadToken)
            {
                IsLoading = false;
            }
        }
    }










    /// <summary>
    ///     Clears the report pane when the selection changes or is removed.
    /// </summary>
    partial void OnSelectedCaseChanged(CaseReportRow? value)
    {
        ReportMarkdown = string.Empty;
        HasReport = false;
        EmptyReportMessage = "Select a case on the left to read its report.";

        _ = LoadSelectedReportAsync(value);
    }










    /// <summary>
    ///     Reads the selected case's stored report and hands it to the markdown viewer unchanged, or
    ///     explains its absence. Stale completions from a previous selection are discarded.
    /// </summary>
    /// <param name="selected">The selected case row, or <see langword="null" /> when the selection was cleared.</param>
    private async Task LoadSelectedReportAsync(CaseReportRow? selected)
    {
        int token = ++_reportLoadToken;

        if (selected is null)
        {
            return;
        }

        IsLoading = true;

        try
        {
            string? report = await _caseDataGateway.GetCaseReportAsync(selected.CaseId).ConfigureAwait(true);

            if (token != _reportLoadToken)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(report))
            {
                HasReport = false;
                EmptyReportHeading = $"Case {selected.CaseId}";
                EmptyReportMessage = "There is no report stored on this case.";
                _logger.LogTrace("Case {CaseId} carries no stored report", selected.CaseId);
                return;
            }

            // The stored text is already markdown and is presented exactly as persisted.
            ReportMarkdown = report;
            HasReport = true;
        }
        catch (Exception ex)
        {
            if (token != _reportLoadToken)
            {
                return;
            }

            _logger.LogError(ex, "Failed to read the report for case {CaseId}", selected.CaseId);
            HasReport = false;
            EmptyReportHeading = $"Case {selected.CaseId}";
            EmptyReportMessage = $"The case report could not be read: {ex.Message}";
        }
        finally
        {
            if (token == _reportLoadToken)
            {
                IsLoading = false;
            }
        }
    }
}
