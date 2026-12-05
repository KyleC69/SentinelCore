// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ProvenanceGateExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.Contracts.Abstractions;
using SentinelCore.Security;
using SentinelCore.Security.Quarantine;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Outermost workflow gate: validates the provenance of every message entering the
///     The Core workflow before any executor — and therefore any model — sees it.
///     Validated messages pass through unchanged. Rejected messages are quarantined
///     unchanged, a rejection notice is yielded to the UI, and no further executor runs.
///     Fail-closed by design.
/// </summary>
[YieldsOutput(typeof(ChatMessage))]
[SendsMessage(typeof(ChatMessage))] // ← MANDATORY: declare output type for compile-time validation
public sealed partial class ProvenanceGateExecutor : SentinelExecutorBase
{
    private readonly ISentinelSecurityService _provenanceService;
    private readonly IQuarantineStore _quarantineStore;








    /// <summary>
    ///     Initializes a new instance of the <see cref="ProvenanceGateExecutor" /> class.
    /// </summary>
    /// <param name="reporter">The system reporter for logging and event publishing.</param>
    /// <param name="provenanceService">The provenance service performing entry-point validation.</param>
    /// <param name="quarantineStore">The store receiving rejected messages, unchanged.</param>
    /// <exception cref="ArgumentNullException">Thrown when any parameter is <c>null</c>.</exception>
    public ProvenanceGateExecutor(ISystemReporter reporter, ISentinelSecurityService provenanceService, IQuarantineStore quarantineStore) : base("ProvenanceGateExecutor", reporter, ExecutorOutputPolicy.CreateExplicitEgress())
    {
        _provenanceService = provenanceService ?? throw new ArgumentNullException(nameof(provenanceService));
        _quarantineStore = quarantineStore ?? throw new ArgumentNullException(nameof(quarantineStore));
    }








    /// <summary>
    ///     Main executor entry point called by the MAF dispatcher. Tracing, reporting,
    ///     null validation, cancellation propagation, and fault handling are owned by the
    ///     <see cref="SentinelExecutorBase" /> envelope.
    /// </summary>
    /// <param name="message">The input message to process.</param>
    /// <param name="context">The workflow context for output yielding.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The validated message, or <c>null</c> when the message was rejected.</returns>
    [MessageHandler]
    public async ValueTask HandleChatMessageAsync(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        await this.RunAsync<ChatMessage?, ChatMessage>(message, context, (_, _) =>
                {
                    // The envelope validated non-null input before invoking this body.
                    Reporter.ReportInfo($"[{Id}] Validating message provenance.");

                    ChatMessage? outcome = ProcessMessage(message!);

                    if (outcome is null)
                    {
                        // A rejected message halts: the notice reaches the operator, nothing crosses the graph.
                        return new ValueTask<StepOutcome<ChatMessage>>(StepOutcome<ChatMessage>.Halt("⚠️ Message rejected: provenance validation failed. The message has been quarantined."));
                    }

                    Reporter.ReportInfo($"[{Id}] Provenance validated. Forwarding message to the safety gate.");
                    return new ValueTask<StepOutcome<ChatMessage>>(StepOutcome<ChatMessage>.Continue(outcome));
                }, $"⚠️ {nameof(ProvenanceGateExecutor)} could not complete provenance validation; the message was not forwarded.",
                cancellationToken).ConfigureAwait(false);
    }








    /// <summary>
    ///     Domain logic: validates provenance and quarantines rejected messages. Validation
    ///     itself throwing is treated as a failure — the message is quarantined and never
    ///     forwarded (fail-closed).
    /// </summary>
    /// <param name="message">The message to validate.</param>
    /// <returns>The validated message, or <c>null</c> when the message was rejected.</returns>
    private ChatMessage? ProcessMessage(ChatMessage message)
    {
        ProvenanceValidationResult result;

        try
        {
            result = _provenanceService.Validate(message);
        }
        catch (Exception ex)
        {
            _quarantineStore.Quarantine(message, ProvenanceFailure.InternalError, $"Validation threw: {ex.Message}");
            Reporter.ReportError($"[{Id}] Provenance validation threw; message quarantined. {ex.Message}", ex);
            return null;
        }

        if (result.IsValid)
        {
            return message;
        }

        // The quarantine store reports the event (reason + detail) through the system
        // reporter — a second report here would duplicate the record.
        _quarantineStore.Quarantine(message, result.Failure, result.Detail);
        return null;
    }
}
