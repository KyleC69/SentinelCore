// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         WhiteListExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using Microsoft.Extensions.Options;

using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.CaseFlow;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Models;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Checks the signal against the operator's whitelist. The list is stored in the database and matched
///     semantically, and is populated only by the operator as a means of silencing benign signals.
/// </summary>
/// <remarks>
///     <para>
///         A whitelisted signal is logged, audited in <c>SignalWhitelistHit</c>, surfaced to the operator, and
///         dead-ends: no case is opened. A signal that is not on the whitelist flows onward through the normal
///         pathway unchanged.
///     </para>
///     <para>
///         The gate is fail-open. If the whitelist is disabled, the signal carries no text, embedding fails, or
///         the store is unreachable, the signal passes through and is investigated. Only the trust boundaries
///         (provenance, safety) fail closed.
///     </para>
///     <para>
///         Only <c>Investigation</c> messages are signals. A conversational message is never suppressed because
///         it happens to resemble a benign signal.
///     </para>
/// </remarks>
[YieldsOutput(typeof(ChatMessage))]
[SendsMessage(typeof(ChatMessage))]
public sealed partial class WhiteListExecutor : SentinelExecutorBase
{

    private readonly ISignalEmbedder _embedder;
    private readonly IOptions<SignalWhitelistOptions> _options;
    private readonly IWhitelistStore _store;
    private const string DefaultSignalSource = "OperatorConsole";
    private const string InvestigationChatType = nameof(ChatType.Investigation);








    /// <summary>
    ///     Initializes a new instance of the <see cref="WhiteListExecutor" /> class.
    /// </summary>
    /// <param name="reporter">The system reporter for logging.</param>
    /// <param name="store">The whitelist store used to look up and audit suppressions.</param>
    /// <param name="embedder">The embedder used to vectorise the inbound signal.</param>
    /// <param name="options">The whitelist options that enable the gate and set the similarity threshold.</param>
    public WhiteListExecutor(ISystemReporter reporter, IWhitelistStore store, ISignalEmbedder embedder, IOptions<SignalWhitelistOptions> options) : base("WhitelistExecutor", reporter, ExecutorOutputPolicy.CreateExplicitEgress())
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _embedder = embedder ?? throw new ArgumentNullException(nameof(embedder));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }








    /// <summary>
    ///     Handles the suppression of a chat message by evaluating it against the operator's whitelist.
    /// </summary>
    /// <param name="message">The chat message to be evaluated.</param>
    /// <param name="context">The workflow context providing execution details.</param>
    /// <param name="ct">The cancellation token to observe while waiting for the task to complete.</param>
    /// <returns>
    ///     The message when it is not whitelisted, or <see langword="null" /> when the whitelist suppressed it and
    ///     the flow must dead-end.
    /// </returns>
    /// <exception cref="OperationCanceledException">Thrown when the operation is canceled.</exception>
    /// <remarks>
    ///     A suppressed signal is never silently dropped: the operator sees a notice explaining that the signal
    ///     was recognised as whitelisted, and the suppression is recorded for later review.
    /// </remarks>
    [MessageHandler]
    public async ValueTask HandleSuppressAsync(ChatMessage? message, IWorkflowContext context, CancellationToken ct = default)
    {
        await this.RunAsync<ChatMessage?, ChatMessage>(message, context, async (ctx, token) =>
                {
                    // The envelope validated non-null input before invoking this body.
                    ChatMessage signal = message!;
                    ChatMessage? result = await ProcessMessageAsync(signal, ctx, token).ConfigureAwait(false);

                    if (result is null)
                    {
                        Reporter.ReportInfo($"[{Id}] Signal suppressed by the operator whitelist; flow ends here.");
                        return StepOutcome<ChatMessage>.Halt($"⚠️ The signal matched the operator whitelist and was suppressed; no case was opened.");
                    }

                    Reporter.ReportInfo($"[{Id}] Signal is not whitelisted; passing through.");
                    return StepOutcome<ChatMessage>.Continue(result);
                },
                $"⚠️ {nameof(WhiteListExecutor)} could not evaluate the operator whitelist; the signal was not forwarded.", ct).ConfigureAwait(false);
    }








    /// <summary>
    ///     Core processing logic: decides whether the inbound signal is on the operator's whitelist.
    /// </summary>
    /// <param name="message">The inbound signal message.</param>
    /// <param name="context">The workflow context used to surface the suppression notice.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>
    ///     The message when it must continue, or <see langword="null" /> when it is whitelisted and the flow must
    ///     dead-end.
    /// </returns>
    private async ValueTask<ChatMessage?> ProcessMessageAsync(ChatMessage message, IWorkflowContext context, CancellationToken ct)
    {
        SignalWhitelistOptions options = _options.Value;

        if (!options.Enabled)
        {
            Reporter.ReportDebug($"[{Id}] Whitelist is disabled; passing the signal through.");
            return message;
        }

        // A conversational message is not a signal and must never be suppressed.
        if (!string.Equals(message.GetChatType(), InvestigationChatType, StringComparison.OrdinalIgnoreCase))
        {
            Reporter.ReportDebug($"[{Id}] Message is not an investigation signal; passing through.");
            return message;
        }

        string signalText = message.Text;
        if (string.IsNullOrWhiteSpace(signalText))
        {
            Reporter.ReportWarning($"[{Id}] Signal carried no text to compare; passing the signal through.");
            return message;
        }

        float[]? embedding = await _embedder.TryEmbedAsync(signalText, ct).ConfigureAwait(false);
        string modelId = embedding is null ? string.Empty : _embedder.ModelId;

        WhitelistMatch? match = await _store.FindMatchAsync(signalText, embedding, modelId, options.SimilarityThreshold, ct).ConfigureAwait(false);

        if (match is null)
        {
            return message;
        }

        string source = string.IsNullOrWhiteSpace(match.Source) ? DefaultSignalSource : match.Source;

        // Audit first: the operator must be able to see the suppression even if the notice cannot be shown.
        SignalWhitelistHit hit = await _store.RecordHitAsync(match, signalText, source, modelId, ct).ConfigureAwait(false);

        Reporter.ReportInfo($"[{Id}] Signal suppressed by whitelist entry {match.SignalWhitelistId} " + $"(match: {match.MatchKind}, score: {match.Score:0.###}, hit id: {hit.Id}, source: {source}).");

        ChatMessage notice = new(ChatRole.Assistant, $"ℹ️ This signal matches whitelist entry #{match.SignalWhitelistId} and is benign by operator definition. " + "It has been logged for review and no investigation was opened.") { AuthorName = "Whitelist" };

        await context.YieldOutputAsync(notice, ct).ConfigureAwait(false);

        return null;
    }
}
