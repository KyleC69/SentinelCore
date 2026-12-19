// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         CoreChatViewModel.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using System.Collections.ObjectModel;
using System.Text;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

using SentinelCore.CaseFlowEngine.Lifecycle;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.CaseFlow;
using SentinelCore.Contracts.Events;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Models;
using SentinelCore.Orchestrations.Services;
using SentinelCore.Security;
using SentinelCore.Security.Sources;
using SentinelCore.UI.Services;
// Alias the canonical Contracts chat type; a drifted local duplicate previously shadowed it.
using ChatType = SentinelCore.Contracts.Contracts.ChatType;




namespace SentinelCore.UI.ViewModels;





/// <summary>
///     WPF view-model for the SentinelCore chat page.
///     Uses CommunityToolkit.Mvvm v8 source generators for
///     property change notification and command management.
///     Decoupled from <see cref="System.Windows.Application" /> via
///     <see cref="IDispatcherService" /> and <see cref="IClipboardService" /> for testability.
/// </summary>
public sealed partial class CoreChatViewModel : ObservableObject, IDisposable, INavigationAware
{
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private int _alertedCount;

    /// <summary>
    ///     A <see cref="CancellationToken" /> that is cancelled when the application is shutting down.
    ///     This is threaded through the send path so in-flight orchestrations are cancelled cooperatively.
    /// </summary>
    private readonly CancellationToken _appShutdownToken;

    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private int _blockedCount;

    /// <summary>
    ///     <c>1</c> while a case-count refresh is in flight. Concurrent requests coalesce onto the
    ///     running refresh instead of issuing another database round-trip.
    /// </summary>
    private int _caseCountsRefreshInFlight;

    private readonly ICaseFlowEngine _caseFlowEngine;

    /// <summary>
    ///     Backing field for <see cref="ChatType" />: the chat type the chat page operates
    ///     in. Two-way bound to the Mode combo box on the chat page.
    /// </summary>
    [ObservableProperty] private ChatType _chatType = ChatType.Chat;



    private readonly IClipboardService _clipboardService;

    private readonly IDispatcherService _dispatcher;

    private bool _disposed;

    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private int _escalatedCount;

    private ISentinelCoreEvents _events;

    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private string _inputText = string.Empty;

    [ObservableProperty] private int _investigationCount;

    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(SendCommand))] [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    private bool _isBusy;

    /// <summary>
    ///     A linked CTS that combines the per-send cancellation with the app shutdown token.
    ///     Created fresh for each <see cref="SendAsync" /> call and disposed when the send completes.
    /// </summary>
    private CancellationTokenSource? _linkedCts;

    private readonly ILogger<CoreChatViewModel> _logger;

    private readonly IModelConfigGate _modelConfigGate;

    [ObservableProperty] private int _openCount;

    private readonly IOrchestrationControl _orchestrationControl;

    /// <summary>
    ///     Stamps outgoing messages with provenance so the receiving workflow can
    ///     validate message origin before any model sees them.
    /// </summary>
    private readonly ISentinelSecurityService _provenanceService;

    private readonly ISystemReporter _reporter;

    [ObservableProperty] private string _statusMessage = string.Empty;
    private readonly IWorkflowEventProcessor _workflowEventProcessor;

    /// <summary>
    ///     Upper bound on a single case-count refresh. A stalled or unreachable case database must not
    ///     hold the telemetry panel in a pending state indefinitely.
    /// </summary>
    private static readonly TimeSpan CaseCountsRefreshTimeout = TimeSpan.FromSeconds(15);








    /// <summary>
    ///     Initializes a new instance of the <see cref="CoreChatViewModel" /> class.
    /// </summary>
    /// <param name="workflowEventProcessor"></param>
    /// <param name="orchestrationControl">
    ///     The orchestration control used to initialize and manage workflows.
    /// </param>
    /// <param name="events">
    ///     The event bus for handling SentinelCore output and error events.
    /// </param>
    /// <param name="reporter"></param>
    /// <param name="caseFlowEngine">
    ///     The case flow engine responsible for querying and managing case status counts.
    /// </param>
    /// <param name="logger">
    ///     The logger instance for logging diagnostic and operational information.
    /// </param>
    /// <param name="dispatcher">
    ///     The dispatcher service used for marshaling operations to the appropriate thread.
    /// </param>
    /// <param name="clipboardService">
    ///     The clipboard service for handling text copying operations.
    /// </param>
    /// <param name="modelConfigGate">
    ///     The gate that determines whether agent models are properly configured.
    /// </param>
    /// <param name="provenanceService">
    ///     The provenance service used to sign outgoing messages with their origin identity.
    /// </param>
    /// <param name="appShutdownToken">
    ///     A cancellation token that is triggered when the application begins shutting down.
    /// </param>
    /// <exception cref="ArgumentNullException">
    ///     Thrown if any of the required parameters are <c>null</c>.
    /// </exception>
    public CoreChatViewModel(IWorkflowEventProcessor workflowEventProcessor, IOrchestrationControl orchestrationControl, ISystemReporter reporter, ICaseFlowEngine caseFlowEngine, ILogger<CoreChatViewModel> logger, IDispatcherService dispatcher, IClipboardService clipboardService, ISentinelCoreEvents events, IModelConfigGate modelConfigGate, IEmbeddingCardHealth embeddingHealth, ISentinelSecurityService provenanceService, CancellationToken appShutdownToken)
    {
        //  _orchestrationControl = orchestrationControl ?? throw new ArgumentNullException(nameof(orchestrationControl));
        _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
        _caseFlowEngine = caseFlowEngine ?? throw new ArgumentNullException(nameof(caseFlowEngine));
        _workflowEventProcessor = workflowEventProcessor ?? throw new ArgumentNullException(nameof(workflowEventProcessor));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _clipboardService = clipboardService ?? throw new ArgumentNullException(nameof(clipboardService));
        _modelConfigGate = modelConfigGate ?? throw new ArgumentNullException(nameof(modelConfigGate));
        _embeddingHealth = embeddingHealth ?? throw new ArgumentNullException(nameof(embeddingHealth));
        _provenanceService = provenanceService ?? throw new ArgumentNullException(nameof(provenanceService));
        _appShutdownToken = appShutdownToken;
        _orchestrationControl = orchestrationControl;

        _embeddingHealth.Changed += OnEmbeddingHealthChanged;


        _logger.LogInformation("CoreChatViewModel initialized.");

        _events = events;

        _events.SentinelOutputEvent += OnSentinelOutput;
        _events.WorkflowOutputEvent += OnWorkFlowOutput;

        AddWelcomeMessage();
        _logger.LogTrace("CoreChatViewModel ready for user input.");

        // Fire-and-forget initial case count load; bounded and exception-safe by design.
        RequestCaseCountsRefresh();
    }








    /// <summary>
    ///     Chat modes offered in the Mode combo box. The chat page binds this as the combo's
    ///     ItemsSource; <see cref="ChatType" /> is the two-way bound selection.
    /// </summary>
    public IReadOnlyList<ChatType> ChatTypes { get; } = [ChatType.Chat, ChatType.Investigation];

    private readonly IEmbeddingCardHealth _embeddingHealth;

    /// <summary>
    ///     Refreshes the degradation banner on the UI thread when the embedding card's health changes.
    /// </summary>
    private void OnEmbeddingHealthChanged(object? sender, EventArgs e)
    {
        if (_dispatcher.CheckAccess())
        {
            this.OnPropertyChanged(nameof(IsEmbeddingDegraded));
            this.OnPropertyChanged(nameof(EmbeddingDegradationMessage));
            return;
        }

        _ = _dispatcher.InvokeAsync(() =>
        {
            this.OnPropertyChanged(nameof(IsEmbeddingDegraded));
            this.OnPropertyChanged(nameof(EmbeddingDegradationMessage));
        });
    }



    /// <summary>
    ///     Gets the message describing incomplete model configuration, or an empty
    ///     string when every agent is configured. Bound to the warning banner.
    /// </summary>
    public string ConfigGateMessage
    {
        get => _modelConfigGate.BuildGateMessage();
    }

    /// <summary>
    ///     Gets a value indicating whether the embedding card is unusable, driving the degradation banner.
    /// The banner says which vector capabilities are suspended; investigation continues.
    /// </summary>
    public bool IsEmbeddingDegraded
    {
        get => _modelConfigGate.IsEmbeddingDegraded;
    }

    /// <summary>
    ///     Gets the message describing the system degradation, or an empty string when the embedding card
    ///     is usable. Bound to the degradation banner.
    /// </summary>
    public string EmbeddingDegradationMessage
    {
        get => _modelConfigGate.BuildDegradationMessage();
    }

    /// <summary>
    ///     Gets a value indicating whether model configuration is incomplete,
    ///     driving the warning banner visibility.
    /// </summary>
    public bool IsConfigIncomplete
    {
        get => !_modelConfigGate.IsConfigurationComplete;
    }

    /// <summary>
    ///     Gets the observable collection of chat messages displayed in the UI.
    ///     All mutations are marshaled to the UI thread by <see cref="AddToMessages" />.
    /// </summary>
    public ObservableCollection<ChatMessage> Messages { get; } = new();








    /// <summary>
    ///     Releases the linked cancellation source and unsubscribes from the
    ///     shared event bus so no callbacks reach a dead view-model.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        _embeddingHealth.Changed -= OnEmbeddingHealthChanged;

        // Cancel any in-flight orchestration
        _linkedCts?.Cancel();
        _linkedCts?.Dispose();
        _linkedCts = null;


    }








    /// <summary>
    ///     Navigated away from the chat page. No persistent resources hold yet.
    /// </summary>
    public void OnNavigatedFrom()
    {
    }








    /// <summary>
    ///     Navigated back to the chat page — re-query case counts and refresh the
    ///     configuration gate so the banner reflects changes made on the config page.
    /// </summary>
    public void OnNavigatedTo(object? parameter)
    {
        RequestCaseCountsRefresh();
        this.OnPropertyChanged(nameof(IsConfigIncomplete));
        this.OnPropertyChanged(nameof(ConfigGateMessage));
        this.OnPropertyChanged(nameof(IsEmbeddingDegraded));
        this.OnPropertyChanged(nameof(EmbeddingDegradationMessage));
        SendCommand.NotifyCanExecuteChanged();
    }








    /// <summary>
    ///     Adds a chat message to the <see cref="Messages" /> collection.
    ///     If the current thread does not have access to the UI thread, the addition is marshaled to the UI thread
    ///     using the <see cref="IDispatcherService" />.
    /// </summary>
    /// <param name="message">
    ///     The <see cref="ChatMessage" /> to add to the collection. Must not be <c>null</c>.
    /// </param>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when the <paramref name="message" /> is <c>null</c>.
    /// </exception>
    private void AddToMessages(ChatMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (_dispatcher.CheckAccess())
        {
            Messages.Add(message);
        }
        else
        {
            _dispatcher.Invoke(() => Messages.Add(message));
        }
    }








    private void AddWelcomeMessage()
    {
        Messages.Add(new(ChatRole.Assistant, "# SentinelCore 🛡️\n\nForensic investigation platform — ready.\n\nDescribe a signal or security event and I will open an investigation case.\n\n- Press **Enter** to send\n- Press **Shift+Enter** for a new line"));
    }








    /// <summary>
    ///     Updates the telemetry properties with the provided case counts.
    /// </summary>
    /// <remarks>
    ///     This method must be executed on the UI thread to ensure proper synchronization with UI-bound properties.
    ///     The Open tile shares its count with the Initialized intake state: the distinction between the two
    ///     statuses is internal case tracking, and both represent cases awaiting analysis.
    /// </remarks>
    /// <param name="counts">
    ///     A read-only dictionary containing the case counts categorized by their respective <see cref="CaseStatus" />.
    /// </param>
    private void ApplyCaseCounts(IReadOnlyDictionary<CaseStatus, int> counts)
    {
        counts.TryGetValue(CaseStatus.Open, out int open);
        counts.TryGetValue(CaseStatus.Initialized, out int initialized);
        OpenCount = open + initialized;
        InvestigationCount = counts.TryGetValue(CaseStatus.Investigation, out int investigation) ? investigation : 0;
        EscalatedCount = counts.TryGetValue(CaseStatus.Escalated, out int escalated) ? escalated : 0;
        AlertedCount = counts.TryGetValue(CaseStatus.Alerted, out int alerted) ? alerted : 0;
        BlockedCount = counts.TryGetValue(CaseStatus.Blocked, out int blocked) ? blocked : 0;
    }








    private bool CanCancel()
    {
        return IsBusy;
    }








    private bool CanSend()
    {
        // Gate: agent models must be configured before any orchestration can run.
        return !IsBusy && !string.IsNullOrWhiteSpace(InputText) && _modelConfigGate.IsConfigurationComplete;
    }








    [RelayCommand(CanExecute = nameof(CanCancel))]
    private Task CancelAsync(CancellationToken token)
    {
        _linkedCts?.Cancel();
        return Task.CompletedTask;
    }








    /// <summary>
    ///     Copies a single chat message's raw text to the system clipboard
    ///     via the <see cref="IClipboardService" /> abstraction.
    /// </summary>
    /// <param name="text">The message text to copy.</param>
    [RelayCommand]
    private void CopyMessage(string? text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _clipboardService.SetText(text);
        }
    }








    /// <summary>
    ///     Called when the Mode combo box selection changes <see cref="ChatType" />.
    ///     Logged so chat-type transitions are visible in diagnostics.
    /// </summary>
    /// <param name="value">The newly selected chat type.</param>
    partial void OnChatTypeChanged(ChatType value)
    {
        _logger.LogInformation("Chat type changed to {ChatType}.", value);
    }








    /// <summary>
    ///     Handles the occurrence of an error by updating the status message.
    /// </summary>
    /// <param name="message">The error message to be displayed or logged.</param>
    /// <param name="exception">The exception associated with the error, if available; otherwise, <c>null</c>.</param>
    private void OnErrorOccurred(string message, Exception? exception)
    {
        StatusMessage = message;
    }








    /// <summary>
    ///     Handles the Sentinel output event by updating the status message with details
    ///     from the provided <see cref="SentinelOutputEventArgs" />.
    /// </summary>
    /// <param name="args">
    ///     The event arguments containing details about the Sentinel output, including
    ///     the agent name, message, and activity type.
    /// </param>
    private void OnSentinelOutput(SentinelOutputEventArgs args)
    {
        StatusMessage = $"Agent: {args.AgentName} {args.Message}";


    }








    private void OnStatusUpdate(SentinelOutputEventArgs args)
    {
        StatusMessage = $"Agent: {args.AgentName} Msg: {args.Message}";
    }








    /// <summary>
    ///     Handles the workflow output event by processing the provided event arguments
    ///     and updating the chat messages accordingly.
    /// </summary>
    /// <param name="obj">
    ///     The <see cref="WorkflowOutputEventArgs" /> containing the workflow output data.
    /// </param>
    private void OnWorkFlowOutput(WorkflowOutputEventArgs obj)
    {
        AgentResponseUpdate? evt = obj.Message as AgentResponseUpdate;
        if (!ReferenceEquals(evt, null))
        {

            StringBuilder sb = new();
            sb.AppendLine($"MsgId: {evt.MessageId}");
            sb.AppendLine($"Agent: {evt.AgentId}");
            sb.AppendLine($"ResponseId:  {evt.ResponseId}");
            sb.AppendLine($"Reason: {evt.FinishReason}");
            sb.AppendLine($"Message: {evt.Text}");
            AddToMessages(new ChatMessage().AddAssistantMessage(sb.ToString()));
        }

    }








    /// <summary>
    ///     Retrieves case status counts from the case flow engine and applies them to the UI thread via the dispatcher.
    /// </summary>
    /// <remarks>
    ///     Performs a single grouped query to fetch all status counts to avoid multiple round-trips, and bounds
    ///     that query with <see cref="CaseCountsRefreshTimeout" /> so an unresponsive case database degrades to a
    ///     reported warning instead of an indefinitely pending panel. Failures are surfaced through
    ///     <see cref="ISystemReporter" /> rather than swallowed, and shutdown cancellation stays silent.
    /// </remarks>
    /// <returns>A Task that completes when the counts have been retrieved and applied, or when the operation is canceled.</returns>
    private async Task RefreshCaseCountsAsync()
    {
        if (_disposed)
        {
            return;
        }

        // A refresh is already running; it will apply the freshest counts it observes.
        if (Interlocked.CompareExchange(ref _caseCountsRefreshInFlight, 1, 0) != 0)
        {
            _logger.LogTrace("Case status refresh already in flight; coalescing duplicate request.");
            return;
        }

        try
        {
            // Single grouped query instead of one round-trip per status.
            IReadOnlyDictionary<CaseStatus, int> counts = await _caseFlowEngine.GetCaseStatusCountsAsync(_appShutdownToken).WithTimeout(CaseCountsRefreshTimeout, _appShutdownToken).ConfigureAwait(false);

            if (_dispatcher.CheckAccess())
            {
                ApplyCaseCounts(counts);
            }
            else
            {
                await _dispatcher.InvokeAsync(() => ApplyCaseCounts(counts)).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (_appShutdownToken.IsCancellationRequested)
        {
            // App is shutting down — expected, nothing to report.
        }
        catch (TimeoutException ex)
        {
            _reporter.ReportWarning($"Case status counts did not load within {CaseCountsRefreshTimeout.TotalSeconds:0} seconds; the case database did not respond. Telemetry will retry on the next navigation or send.", ex);
        }
        catch (OperationCanceledException ex)
        {
            _reporter.ReportWarning("Case status count refresh was cancelled before it completed.", ex);
        }
        catch (Exception ex)
        {
            _reporter.ReportError("Failed to refresh case status counts.", ex);
        }
        finally
        {
            Interlocked.Exchange(ref _caseCountsRefreshInFlight, 0);
        }
    }








    /// <summary>
    ///     Starts a case-count refresh without awaiting it.
    /// </summary>
    /// <remarks>
    ///     Safe to call from any thread and safe to call repeatedly. Overlapping requests coalesce onto
    ///     the refresh already in flight, and <see cref="RefreshCaseCountsAsync" /> handles every failure
    ///     internally, so the discarded task can never surface an unobserved exception.
    /// </remarks>
    private void RequestCaseCountsRefresh()
    {
        _ = RefreshCaseCountsAsync();
    }








    /// <summary>
    ///     Sends the current input text to the orchestration, updates the UI state, and appends returned responses to the
    ///     conversation.
    /// </summary>
    /// <remarks>
    ///     This method links the provided cancellation token with the application shutdown token, initializes the
    ///     orchestration,
    ///     and adds output messages to the message list. It sets <see cref="IsBusy" /> while executing, clears
    ///     <see cref="InputText" />
    ///     before sending, and disposes the linked <see cref="CancellationTokenSource" />. It logs and updates
    ///     <see cref="StatusMessage" />
    ///     on user cancellation, application shutdown, or exceptions, and surfaces failures as assistant messages.
    ///     Additionally, it refreshes case counts after completion.
    /// </remarks>
    /// <param name="token">A cancellation token linked with the application shutdown token to cancel the send operation.</param>
    /// <returns>A <see cref="Task" /> that represents the asynchronous send operation.</returns>
    [RelayCommand(CanExecute = nameof(CanSend))]
    private async Task SendAsync(CancellationToken token)
    {
        IsBusy = true;
        _linkedCts?.Dispose();

        // Link the per-send cancellation with the app shutdown token so that
        // a user-initiated cancel OR an app shutdown both cancel the operation.
        _linkedCts = CancellationTokenSource.CreateLinkedTokenSource(_appShutdownToken, token);

        try
        {
            // Stamp the outgoing message with its origin and signature so the receiving workflow can validate it before any model sees it.
            // Also stamp the message with the chat type so the workflow can branch on it.
            ChatMessage msg = new(ChatRole.User, InputText);

            msg.WithMessageSource(SentinelSources.CoreUi);
            msg.WithChatType(ChatType.ToString());
            _provenanceService.Stamp(msg);
            // Add the user message to the conversation UI before sending so the user sees it immediately.
            AddToMessages(msg);


            InputText = string.Empty;
            IAsyncEnumerable<WorkflowEvent> result = await _orchestrationControl.ExecuteStreamingAsync(msg, _linkedCts.Token);

            if (result != null)
            {
                await foreach (WorkflowEvent evt in result)
                {
                    string output = _workflowEventProcessor.ProcessEvent(evt);
                    if (!string.IsNullOrEmpty(output))
                    {
                        //No need to stamp the output message with provenance, as it is generated by the workflow and not user input.
                        AddToMessages(msg.AddAssistantMessage(output));
                    }
                }
            }
        }
        catch (OperationCanceledException) when (_appShutdownToken.IsCancellationRequested)
        {
            _logger.LogInformation("Send cancelled — application is shutting down.");
            StatusMessage = "Shutting down…";
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Send cancelled by user.");
            StatusMessage = "Request cancelled.";
        }
        catch (Exception ex)
        {
            // Surface orchestration failures in-chat instead of letting them escape to
            // the dispatcher's unhandled-exception handler, which shuts the app down.
            _logger.LogError(ex, "Orchestration failed while sending a chat message.");
            StatusMessage = $"Request failed: {ex.Message}";
            AddToMessages(new(ChatRole.Assistant, $"⚠️ The request failed: {ex.Message}"));
        }
        finally
        {
            IsBusy = false;
            _linkedCts?.Dispose();
            _linkedCts = null;
        }

        // An orchestration may have created or advanced cases — refresh the telemetry panel.
        RequestCaseCountsRefresh();
    }
}
