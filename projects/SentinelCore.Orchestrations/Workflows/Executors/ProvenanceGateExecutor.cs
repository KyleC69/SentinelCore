// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ProvenanceGateExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  121010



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
/// <param name="reporter">The system reporter for logging and event publishing.</param>
/// <param name="provenanceService">The provenance service performing entry-point validation.</param>
/// <param name="quarantineStore">The store receiving rejected messages, unchanged.</param>
/// <exception cref="ArgumentNullException">Thrown when any parameter is <c>null</c>.</exception>
[YieldsOutput(typeof(ChatMessage))]
[SendsMessage(typeof(ChatMessage))] // ← MANDATORY: declare output type for compile-time validation
public sealed partial class ProvenanceGateExecutor(ISystemReporter reporter, ISentinelSecurityService provenanceService, IQuarantineStore quarantineStore)
    : Executor<ChatMessage, ChatMessage>("ProvenanceGateExecutor")
{
    private readonly ISentinelSecurityService _provenanceService = provenanceService ?? throw new ArgumentNullException(nameof(provenanceService));
    private readonly IQuarantineStore _quarantineStore = quarantineStore ?? throw new ArgumentNullException(nameof(quarantineStore));
    private readonly ISystemReporter _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));








    /// <summary>
    ///     Main executor entry point called by the MAF dispatcher. A validated message is returned, which the
    ///     typed base dispatches to the safety gate; a rejected message is never dispatched, and the rejection
    ///     notice is yielded to the operator instead.
    /// </summary>
    /// <param name="message">The input message to process.</param>
    /// <param name="context">The workflow context for output yielding.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The validated message, or <see langword="null" /> when the message was rejected and nothing may be dispatched.</returns>
    public override async ValueTask<ChatMessage> HandleAsync(ChatMessage message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        _reporter.ReportInfo($"[{Id}] Validating message provenance.");

        ChatMessage? validated = ProcessMessage(message);

        if (validated is null)
        {
            // A rejected message halts: the notice reaches the operator, nothing crosses the graph.
            await context.YieldOutputAsync(new ChatMessage(ChatRole.Assistant, "⚠️ Message rejected: provenance validation failed. The message has been quarantined."), cancellationToken).ConfigureAwait(false);
            return null!;
        }

        _reporter.ReportInfo($"[{Id}] Provenance validated. Forwarding message to the safety gate.");

        return validated;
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
            _reporter.ReportError($"[{Id}] Provenance validation threw; message quarantined. {ex.Message}", ex);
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
