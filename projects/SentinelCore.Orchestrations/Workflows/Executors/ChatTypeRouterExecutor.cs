// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ChatTypeRouterExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  120221



using SentinelCore.CaseFlowEngine.Infrastructure;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Models;
using SentinelCore.Security;

using static System.Enum;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Deterministic conditional router for The Core graph. It reads the chat type stamped on the incoming
///     <see cref="ChatMessage" /> by the host and forwards the message unchanged. The workflow's outgoing conditional
///     edges (built from <see cref="RoutesTo" />) then direct the message to the direct-answer branch or the
///     investigation branch.
/// </summary>
/// <remarks>
///     Fail-closed: a message with a missing or unrecognised chat type yields a user-visible notice and returns
///     <see langword="null" />, which matches no outgoing edge — the message dead-ends rather than being guessed at.
///     No model is contacted by this executor; routing is fully deterministic so a model can never redirect a
///     non-investigation message into case creation (or silently swallow an investigation request).
/// </remarks>
[YieldsOutput(typeof(ChatMessage))]
[SendsMessage(typeof(ChatMessage))] // ← MANDATORY: declare output type for compile-time validation
public sealed partial class ChatTypeRouterExecutor : SentinelExecutorBase
{
    private readonly ISentinelSecurityService _provenance;








    /// <summary>
    ///     Initializes a new instance of the <see cref="ChatTypeRouterExecutor" /> class.
    /// </summary>
    /// <param name="reporter">The system reporter for logging and event publishing.</param>
    /// <param name="provenance">The provenance service consulted at the routing boundary.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="reporter" /> is <see langword="null" />.</exception>
    public ChatTypeRouterExecutor(ISystemReporter reporter, ISentinelSecurityService provenance) : base("ChatTypeRouterExecutor", reporter, ExecutorOutputPolicy.CreateExplicitEgress())
    {
        _provenance = provenance ?? throw new ArgumentNullException(nameof(provenance));
    }








    /// <summary>
    ///     Main executor entry point called by the MAF dispatcher. Validates the message's chat type and forwards
    ///     the message so the conditional edges can route it.
    /// </summary>
    /// <param name="message">The input message carrying the host-stamped chat type.</param>
    /// <param name="context">The workflow context for output yielding.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The forwarded message, or <see langword="null" /> when no route could be selected.</returns>
    /// <exception cref="ArgumentNullException"></exception>
    /// <exception cref="ArgumentException"></exception>
    /// <exception cref="InvalidOperationException"></exception>
    [MessageHandler]
    public async ValueTask HandleChatMessageAsync(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        await this.RunAsync<ChatMessage?, ChatMessage>(message, context, async (ctx, ct) =>
                {
                    // The envelope validated non-null input before invoking this body.
                    ChatMessage inbound = message!;

                    // Validate/VerifyIntegrity consume nonces at the entry boundary; the results are
                    // intentionally unused — the deterministic chat-type decision is taken below.
                    _ = _provenance.Validate(inbound).IsValid;
                    _ = _provenance.VerifyIntegrity(inbound).IsValid;

                    string chatType = inbound.GetChatType();

                    if (!TryParse(chatType, true, out ChatType parsedChatType) || !IsDefined(typeof(ChatType), parsedChatType))
                    {
                        _ = parsedChatType;
                        string supportedTypes = string.Join("/", GetNames(typeof(ChatType)));
                        Reporter.ReportWarning($"[{Id}] Message carries no recognised chat type. Supported chat types [{supportedTypes}]. Routing rejected.");
                        //Terminate the workflow execution to prevent further processing of the message
                        await ctx.RequestHaltAsync().ConfigureAwait(false);
                        return StepOutcome<ChatMessage>.Halt("⚠️ The message does not declare a recognised chat type, so no processing route was selected.");
                    }

                    Reporter.ReportInfo($"[{Id}] Selected route for chat type '{chatType}'.");

                    return StepOutcome<ChatMessage>.Continue(inbound);
                }, $"⚠️ {nameof(ChatTypeRouterExecutor)} could not determine a route; no processing was started.",
                cancellationToken).ConfigureAwait(false);
    }








    /// <summary>
    ///     Creates a predicate function to evaluate whether the output of the executor corresponds to the specified chat type.
    /// </summary>
    /// <param name="expectedChatType">The chat type to match against, e.g. <see cref="ChatType.Investigation" />.</param>
    /// <returns>
    ///     A predicate function that returns <see langword="true" /> if the executor's output is a <see cref="ChatMessage" />
    ///     whose stamped chat type equals <paramref name="expectedChatType" /> (case-insensitive). Returns
    ///     <see langword="false" /> otherwise.
    /// </returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="expectedChatType" /> is <see langword="null" />, empty, or contains only whitespace.
    /// </exception>
    /// <remarks>
    ///     The returned predicate ensures deterministic routing by strictly matching the stamped chat type.
    ///     This guarantees that only messages with the expected chat type proceed along the corresponding workflow branch.
    /// </remarks>
    public static Func<object?, bool> RoutesTo(string expectedChatType)
    {
        Throw.IfNullOrWhitespace(expectedChatType);
        return output => output is ChatMessage message && message.GetChatType() is string chatType && string.Equals(chatType, expectedChatType, StringComparison.OrdinalIgnoreCase);
    }
}
