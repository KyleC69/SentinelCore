// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         SettingsViewModel.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Microsoft.Extensions.Logging;

using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Infrastructure.Settings;
using SentinelCore.UI.Services;




namespace SentinelCore.UI.ViewModels;





/// <summary>
///     View-model for the Settings page: the runtime options that have no dedicated facility.
/// </summary>
/// <remarks>
///     <para>
///         Models, Signal Whitelist entries, and MCP servers keep their own pages. This page owns the
///         options that had no home: orchestration budgets, notifications, safety, RAG, domain
///         knowledge, the whitelist component's options (Enabled, threshold, operator identity),
///         and the diagnostics switches. Provenance stays a read-only view of provenance because
///         it applies at service construction.
///     </para>
///     <para>
///         The Database and Knowledge Base area is reserved; its design is pending, so the page shows
///         that the area exists and makes no claim about behaviour.
///     </para>
/// </remarks>
public sealed partial class SettingsViewModel : ObservableObject, INavigationAware
{



    [ObservableProperty] private int _agentCallTimeoutMinutes = 5;

    [ObservableProperty] private int _agentInitializationTimeoutMinutes = 5;

    [ObservableProperty] private int _classificationTimeoutMinutes = 10;

    [ObservableProperty] private bool _chatClientLoggingEnabled = true;

    [ObservableProperty] private bool _domainKnowledgeEnabled = true;

    [ObservableProperty] private int _domainKnowledgeMaxResults = 5;

    [ObservableProperty] private double _domainKnowledgeRelevanceThreshold = 0.5;

    [ObservableProperty] private int _executionTimeoutMinutes = 10;

    [ObservableProperty] private bool _isBusy;

    private readonly ILogger<SettingsViewModel> _logger;

    [ObservableProperty] private NotificationSeverity _minimumSeverity = NotificationSeverity.Info;

    [ObservableProperty] private bool _openTelemetryLoggingEnabled = true;

    [ObservableProperty] private bool _openTelemetryTracingEnabled = true;

    [ObservableProperty] private string _provenanceSummary = string.Empty;

    [ObservableProperty] private bool _ragAutoInjectEnabled = true;

    [ObservableProperty] private int _ragMaxContextSize = 4000;

    [ObservableProperty] private int _ragMaxResults = 5;

    [ObservableProperty] private double _ragRelevanceThreshold = 0.5;

    [ObservableProperty] private bool _ragSearchEnabled = true;

    [ObservableProperty] private bool _ragToolEnabled = true;

    [ObservableProperty] private string _resultMessage = string.Empty;

    [ObservableProperty] private int _runShutdownTimeoutSeconds = 30;

    [ObservableProperty] private int _runStartupTimeoutMinutes = 2;

    [ObservableProperty] private bool _safetyStopOnFirstBlock = true;

    [ObservableProperty] private bool _safetyTreatRuleErrorsAsBlocks = true;

    [ObservableProperty] private int _safetyWarningEscalationScoreThreshold = 10;
    private readonly RuntimeSettingsService _settings;

    [ObservableProperty] private string _settingsPath = string.Empty;

    [ObservableProperty] private bool _showResult;

    [ObservableProperty] private bool _showStatusUpdates = true;

    [ObservableProperty] private int _subWorkflowTimeoutMinutes = 12;

    [ObservableProperty] private bool _whitelistEnabled = true;

    [ObservableProperty] private string _whitelistOperatorIdentity = "Operator";

    [ObservableProperty] private double _whitelistSimilarityThreshold = 0.92;








    /// <summary>
    ///     Creates the view-model.
    /// </summary>
    /// <param name="settings">The runtime settings reader and writer.</param>
    /// <param name="logger">The logger for this view-model.</param>
    public SettingsViewModel(RuntimeSettingsService settings, ILogger<SettingsViewModel> logger)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }








    /// <summary>
    ///     Gets the notification severities for the severity combo box.
    /// </summary>
    public IReadOnlyList<NotificationSeverity> Severities { get; } = Enum.GetValues<NotificationSeverity>();








    public void OnNavigatedFrom()
    {
    }








    public void OnNavigatedTo(object? parameter)
    {
        Load();
    }








    /// <summary>
    ///     Reloads every section from the settings in force.
    /// </summary>
    public void Load()
    {
        try
        {
            RuntimeSettingsDocument document = _settings.GetCurrentDocument();

            AgentCallTimeoutMinutes = document.Orchestration.AgentCallTimeoutMinutes;
            AgentInitializationTimeoutMinutes = document.Orchestration.AgentInitializationTimeoutMinutes;
            ClassificationTimeoutMinutes = document.Orchestration.ClassificationTimeoutMinutes;
            ExecutionTimeoutMinutes = document.Orchestration.ExecutionTimeoutMinutes;
            RunShutdownTimeoutSeconds = document.Orchestration.RunShutdownTimeoutSeconds;
            SubWorkflowTimeoutMinutes = document.Orchestration.SubWorkflowTimeoutMinutes;
            RunStartupTimeoutMinutes = document.Orchestration.RunStartupTimeoutMinutes;

            ShowStatusUpdates = document.Notifications.ShowStatusUpdates;
            MinimumSeverity = document.Notifications.MinimumSeverity;

            SafetyStopOnFirstBlock = document.Safety.StopOnFirstBlock;
            SafetyTreatRuleErrorsAsBlocks = document.Safety.TreatRuleErrorsAsBlocks;
            SafetyWarningEscalationScoreThreshold = document.Safety.WarningEscalationScoreThreshold;

            RagSearchEnabled = document.Rag.Enabled;
            RagAutoInjectEnabled = document.Rag.AutoInjectEnabled;
            RagMaxResults = document.Rag.MaxResults;
            RagMaxContextSize = document.Rag.MaxContextSize;
            RagRelevanceThreshold = document.Rag.RelevanceThreshold;
            RagToolEnabled = document.Rag.ToolEnabled;

            DomainKnowledgeEnabled = document.DomainKnowledge.Enabled;
            DomainKnowledgeMaxResults = document.DomainKnowledge.MaxResults;
            DomainKnowledgeRelevanceThreshold = document.DomainKnowledge.RelevanceThreshold;

            WhitelistEnabled = document.SignalWhitelist.Enabled;
            WhitelistOperatorIdentity = document.SignalWhitelist.OperatorIdentity;
            WhitelistSimilarityThreshold = document.SignalWhitelist.SimilarityThreshold;

            ChatClientLoggingEnabled = document.Diagnostics.ChatClientLoggingEnabled;
            OpenTelemetryTracingEnabled = document.Diagnostics.OpenTelemetryTracingEnabled;
            OpenTelemetryLoggingEnabled = document.Diagnostics.OpenTelemetryLoggingEnabled;

            ProvenanceSummary = $"Replay cache: {document.Provenance.MaxReplayCacheSize} entries · " + $"timestamp tolerance: {document.Provenance.TimestampTolerance.TotalMinutes:0} minutes · " + $"quarantine: {document.Provenance.QuarantineDirectory}. The signing key is install material and is never shown.";

            SettingsPath = RuntimeSettingsServiceExtensions.ResolveSettingsPath();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load runtime settings.");
            ResultMessage = $"Error loading settings: {ex.Message}";
            ShowResult = true;
        }
    }








    /// <summary>
    ///     Validates and persists the edited sections.
    /// </summary>
    [RelayCommand]
    private void Save()
    {
        IsBusy = true;
        ShowResult = false;

        try
        {
            RuntimeSettingsDocument document = _settings.GetCurrentDocument();

            document.Orchestration.AgentCallTimeoutMinutes = AgentCallTimeoutMinutes;
            document.Orchestration.AgentInitializationTimeoutMinutes = AgentInitializationTimeoutMinutes;
            document.Orchestration.ClassificationTimeoutMinutes = ClassificationTimeoutMinutes;
            document.Orchestration.ExecutionTimeoutMinutes = ExecutionTimeoutMinutes;
            document.Orchestration.RunShutdownTimeoutSeconds = RunShutdownTimeoutSeconds;
            document.Orchestration.SubWorkflowTimeoutMinutes = SubWorkflowTimeoutMinutes;
            document.Orchestration.RunStartupTimeoutMinutes = RunStartupTimeoutMinutes;

            document.Notifications.ShowStatusUpdates = ShowStatusUpdates;
            document.Notifications.MinimumSeverity = MinimumSeverity;

            document.Safety = document.Safety with { StopOnFirstBlock = SafetyStopOnFirstBlock, TreatRuleErrorsAsBlocks = SafetyTreatRuleErrorsAsBlocks, WarningEscalationScoreThreshold = SafetyWarningEscalationScoreThreshold };

            document.Rag.Enabled = RagSearchEnabled;
            document.Rag.AutoInjectEnabled = RagAutoInjectEnabled;
            document.Rag.MaxResults = RagMaxResults;
            document.Rag.MaxContextSize = RagMaxContextSize;
            document.Rag.RelevanceThreshold = RagRelevanceThreshold;
            document.Rag.ToolEnabled = RagToolEnabled;

            document.DomainKnowledge.Enabled = DomainKnowledgeEnabled;
            document.DomainKnowledge.MaxResults = DomainKnowledgeMaxResults;
            document.DomainKnowledge.RelevanceThreshold = DomainKnowledgeRelevanceThreshold;

            document.SignalWhitelist.Enabled = WhitelistEnabled;
            document.SignalWhitelist.OperatorIdentity = WhitelistOperatorIdentity;
            document.SignalWhitelist.SimilarityThreshold = WhitelistSimilarityThreshold;

            document.Diagnostics.ChatClientLoggingEnabled = ChatClientLoggingEnabled;
            document.Diagnostics.OpenTelemetryTracingEnabled = OpenTelemetryTracingEnabled;
            document.Diagnostics.OpenTelemetryLoggingEnabled = OpenTelemetryLoggingEnabled;

            SettingsSaveResult result = _settings.SaveDocument(document);

            ResultMessage = result.IsSuccess ? "Settings saved." : string.Join(Environment.NewLine, result.Failures);
            ShowResult = true;

            if (result.IsSuccess)
            {
                _logger.LogInformation("Runtime settings saved.");
                Load();
            }
            else
            {
                _logger.LogWarning("Runtime settings were rejected: {Failures}", ResultMessage);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save runtime settings.");
            ResultMessage = $"Error saving settings: {ex.Message}";
            ShowResult = true;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
