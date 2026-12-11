// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         SecurityGate.cs
// Author: Kyle L. Crowder
// Build Num:  121010



using SentinelCore.Contracts.Abstractions;
using SentinelCore.Security;
using SentinelCore.Security.Quarantine;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Model-boundary provenance re-check for The Core graph. Runs after the safety, pattern, and whitelist filters
///     and immediately before routing, re-verifying message integrity without consuming the nonce — the entry
///     gate already consumed it. Validated messages are forwarded unchanged; rejected messages are quarantined
///     unchanged, a rejection notice is yielded to the UI, and <see langword="null" /> is returned so no outgoing
///     conditional edge matches and the message dead-ends. Fail-closed by design.
/// </summary>
/// <remarks>
///     Routing is not performed here: <see cref="ChatTypeRouterExecutor" /> owns the deterministic chat-type decision
///     so this executor remains a single-responsibility security check with no model contact.
/// </remarks>
/// <param name="reporter">The system reporter for logging and event publishing.</param>
/// <param name="provenanceService">The provenance service for model-boundary integrity re-validation.</param>
/// <param name="quarantineStore">The store receiving messages that fail re-validation, unchanged.</param>
/// <exception cref="ArgumentNullException">Thrown when any parameter is <see langword="null" />.</exception>
[YieldsOutput(typeof(ChatMessage))]
[SendsMessage(typeof(ChatMessage))] // ← MANDATORY: declare output type for compile-time validation
public sealed partial class SecurityGate(ISystemReporter reporter, ISentinelSecurityService provenanceService, IQuarantineStore quarantineStore)
    : Executor<ChatMessage, ChatMessage>("SecurityGate")
{
    private readonly ISentinelSecurityService _provenanceService = provenanceService ?? throw new ArgumentNullException(nameof(provenanceService));
    private readonly IQuarantineStore _quarantineStore = quarantineStore ?? throw new ArgumentNullException(nameof(quarantineStore));
    private readonly ISystemReporter _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));








    /// <summary>
    ///     Handles incoming chat messages by re-validating their provenance and returning them when valid so the
    ///     typed base dispatches them.
    /// </summary>
    /// <param name="message">The chat message to process.</param>
    /// <param name="context">The workflow context used for yielding outputs.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>
    ///     The validated <see cref="ChatMessage" />, or <see langword="null" /> if the message was rejected or an error
    ///     occurred, in which case nothing is dispatched.
    /// </returns>
    /// <remarks>
    ///     This method ensures integrity by re-checking the provenance of the message before forwarding it.
    ///     If the message is invalid or an exception occurs, appropriate error handling is performed,
    ///     including reporting the issue and yielding an error message to the workflow context.
    /// </remarks>
    public override async ValueTask<ChatMessage> HandleAsync(ChatMessage message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        ChatMessage inbound = message;

        // --- Defense in depth: integrity re-check before routing and any model contact.
        // The entry gate already consumed the nonce, so calling Validate here would reject every
        // message as a replay — only the non-consuming integrity check runs. ---
        if (!ValidateIntegrity(inbound))
        {
            // A rejected message halts: the notice reaches the operator, nothing crosses the graph.
            await context.YieldOutputAsync(new ChatMessage(ChatRole.Assistant, "⚠️ Message rejected: provenance validation failed. The message has been quarantined."), cancellationToken).ConfigureAwait(false);
            return null!;
        }

        _reporter.ReportInfo($"[{Id}] Integrity re-check passed. Forwarding message to the chat-type router.");

        return inbound;
    }








    /// <summary>
    ///     Defense-in-depth integrity re-check performed immediately before the routing decision
    ///     (and therefore before any model contact). Quarantines the message unchanged when
    ///     validation does not pass; validation throwing is treated as a failure.
    /// </summary>
    /// <param name="message">The message to re-validate.</param>
    /// <returns><c>true</c> when the message may proceed to the model; <c>false</c> when it was quarantined.</returns>
    private bool ValidateIntegrity(ChatMessage message)
    {
        ProvenanceValidationResult integrity;

        try
        {
            integrity = _provenanceService.VerifyIntegrity(message);
        }
        catch (Exception ex)
        {
            _quarantineStore.Quarantine(message, ProvenanceFailure.InternalError, $"Integrity validation threw: {ex.Message}");
            _reporter.ReportError($"[{Id}] Integrity validation threw; message quarantined. {ex.Message}", ex);
            return false;
        }

        if (integrity.IsValid)
        {
            return true;
        }

        _quarantineStore.Quarantine(message, integrity.Failure, integrity.Detail);
        _reporter.ReportError($"[{Id}] Message quarantined at model boundary. Reason: {integrity.Failure}. Detail: {integrity.Detail}");
        return false;
    }
}
