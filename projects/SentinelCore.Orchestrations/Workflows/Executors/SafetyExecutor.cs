// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         SafetyExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using System.Text;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Contracts.Safety;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Agents.AgentPresets;
using SentinelCore.Safety;

using SentinelChatMessageExtensions = SentinelCore.Orchestrations.Models.ChatMessageExtensions;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Evaluates an incoming message using the configured safety rule engine, stamps the canonical
///     safety metadata keys onto the message, and yields an operator-facing blocked response when the
///     message is blocked. When a warning meets the review threshold, the executor hands the message
///     to the <see cref="AgentPreset.SafetyAgent" /> for a final verdict. The executor never mutates
///     case state; status transitions are handled by <see cref="CaseStatusRouterExecutor" />.
/// </summary>
/// <param name="engine">The safety rule engine that evaluates the message.</param>
/// <param name="options">Runtime safety options, including the blocked-response message template.</param>
/// <param name="agentFactory">The agent factory used to create the review agent on demand.</param>
/// <param name="reporter">The system reporter used for logging safety events.</param>
/// <param name="logger">The logger for this executor.</param>
/// <param name="orchestration">The orchestration budgets that bound the review agent call.</param>
/// <exception cref="ArgumentNullException">
///     Thrown when any required dependency is <see langword="null" />.
/// </exception>
[YieldsOutput(typeof(ChatMessage))]
public sealed partial class SafetyExecutor(ISafetyRuleEngine engine, SafetyEngineOptions options, ISentinelAgentFactory agentFactory, ISystemReporter reporter, ILogger<SafetyExecutor> logger, IOptionsMonitor<OrchestrationOptions> orchestration) : Executor<ChatMessage, ChatMessage>("SafetyExecutor")
{
    private readonly ISentinelAgentFactory _agentFactory = agentFactory ?? throw new ArgumentNullException(nameof(agentFactory));
    private readonly ISafetyRuleEngine _engine = engine ?? throw new ArgumentNullException(nameof(engine));
    private readonly ILogger<SafetyExecutor> _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly SafetyEngineOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly IOptionsMonitor<OrchestrationOptions> _orchestration = orchestration ?? throw new ArgumentNullException(nameof(orchestration));
    private readonly ISystemReporter _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));








    /// <summary>
    ///     Evaluates the incoming message against the configured safety rules. If a warning meets the review
    ///     threshold, the message is forwarded to the safety review agent for a final verdict. Safety metadata
    ///     is stamped onto the message and a blocked response is yielded when the final verdict is blocked.
    /// </summary>
    /// <param name="message">The message to evaluate.</param>
    /// <param name="context">The workflow context for shared state and yielding output.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The original message with final safety metadata stamped.</returns>
    public override async ValueTask<ChatMessage> HandleAsync(ChatMessage message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(context);

        _logger.LogDebug("[{ExecutorId}] Starting safety evaluation.", Id);
        _reporter.ReportInfo($"[{Id}] Starting safety evaluation.");

        SafetyEvaluationResult result = await _engine.EvaluateAsync(new SafetyEvaluationContext(new List<ChatMessage> { message }), cancellationToken).ConfigureAwait(false);

        _logger.LogDebug("[{ExecutorId}] Rule evaluation complete: IsAllowed={IsAllowed}, Score={Score}, Severity={Severity}, Summary={Summary}", Id, result.IsAllowed, result.TotalScore, result.HighestSeverity, result.Summary);

        _reporter.ReportInfo($"[{Id}] Rule evaluation complete: IsAllowed={result.IsAllowed}, Score={result.TotalScore}, Severity={result.HighestSeverity}.");

        SafetyVerdict verdict = await ResolveFinalVerdictAsync(message, result, cancellationToken).ConfigureAwait(false);

        StampSafetyMetadata(message, verdict);

        // Preserve the validated prompt in shared state so downstream consumers (e.g. direct answer) can read it.
        await context.QueueStateUpdateAsync(WorkFlowStateKeys.PROMPT, message, "SharedState", cancellationToken).ConfigureAwait(false);

        if (!verdict.IsAllowed)
        {
            await YieldBlockedResponseAsync(context, verdict, cancellationToken).ConfigureAwait(false);
        }

        return message;
    }








    /// <summary>
    ///     Builds the prompt messages handed to the safety review agent.
    /// </summary>
    private static List<ChatMessage> BuildReviewPrompt(ChatMessage message, SafetyEvaluationResult result)
    {
        StringBuilder details = new();
        details.AppendLine("The automated safety rule engine has flagged the following user message for review.");
        details.AppendLine();
        details.AppendLine("User message:");
        details.AppendLine(message.Text);
        details.AppendLine();
        details.AppendLine($"Safety score: {result.TotalScore}");
        details.AppendLine($"Highest severity: {result.HighestSeverity}");
        details.AppendLine($"Rule engine summary: {result.Summary}");

        if (result.MatchedIndicators.Count > 0)
        {
            details.AppendLine();
            details.AppendLine("Matched indicators:");
            foreach (SafetyIndicator indicator in result.MatchedIndicators)
            {
                details.AppendLine($"- {indicator.Term} (category: {indicator.Category}, score: {indicator.Weight})");
            }
        }

        details.AppendLine();
        details.AppendLine("Based on the message and the rule engine findings above, return exactly one word: ALLOW or BLOCK.");

        return
        [
                new ChatMessage(ChatRole.System, "You are the SentinelCore safety review agent. Your only job is to review a user message that the automated safety rule engine has flagged and return exactly one word: ALLOW or BLOCK."),
                new ChatMessage(ChatRole.User, details.ToString())
        ];
    }








    /// <summary>
    ///     Parses the review agent's text response as a block decision.
    /// </summary>
    private static bool IsReviewBlock(string reviewText)
    {
        if (string.IsNullOrWhiteSpace(reviewText))
        {
            return true;
        }

        string upper = reviewText.ToUpperInvariant();

        // If the response explicitly contains BLOCK, treat as block.
        if (upper.Contains("BLOCK"))
        {
            return true;
        }

        // If the response explicitly contains ALLOW, treat as allow.
        if (upper.Contains("ALLOW"))
        {
            return false;
        }

        // Anything else is ambiguous; fail safe.
        return true;
    }








    /// <summary>
    ///     Invokes the safety review agent and returns a verdict based on its response.
    ///     Any failure during review is treated as a block to preserve fail-safe behavior.
    /// </summary>
    private async ValueTask<SafetyVerdict> RequestReviewAsync(ChatMessage message, SafetyEvaluationResult result, CancellationToken cancellationToken)
    {
        try
        {
            AIAgent reviewAgent = await _agentFactory.CreateAgentAsync(new AgentCreationRequest { Preset = AgentPreset.SafetyAgent }, cancellationToken).ConfigureAwait(false);

            List<ChatMessage> reviewPrompt = BuildReviewPrompt(message, result);
            AgentResponse reviewResponse = await reviewAgent.RunAsync(reviewPrompt, null, null, cancellationToken).WaitAsync(_orchestration.CurrentValue.AgentCallTimeout, cancellationToken).ConfigureAwait(false);

            string reviewText = reviewResponse.Text?.Trim() ?? string.Empty;

            _logger.LogDebug("[{ExecutorId}] Review agent returned: {ReviewText}", Id, reviewText);
            _reporter.ReportInfo($"[{Id}] Safety review agent returned: {reviewText}");

            if (IsReviewBlock(reviewText))
            {
                _reporter.ReportWarning($"[{Id}] Safety review agent decided to block the message.");
                return new SafetyVerdict(false, "blocked", result.TotalScore, result.HighestSeverity, $"Review agent blocked: {reviewText}");
            }

            _reporter.ReportInfo($"[{Id}] Safety review agent allowed the message; marking as reviewed.");
            return new SafetyVerdict(true, "reviewed", result.TotalScore, result.HighestSeverity, $"Review agent allowed: {reviewText}");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[{ExecutorId}] Safety review agent failed; failing safe to blocked.", Id);
            _reporter.ReportError($"[{Id}] Safety review agent failed; failing safe to blocked: {ex.Message}");
            return new SafetyVerdict(false, "blocked", result.TotalScore, result.HighestSeverity, $"Review agent failure: {ex.Message}");
        }
    }








    /// <summary>
    ///     Resolves the final verdict. If the rule engine blocked the message, or if warnings do not meet
    ///     the review threshold, the rule-engine result is used directly. Otherwise the safety review agent
    ///     is invoked.
    /// </summary>
    private async ValueTask<SafetyVerdict> ResolveFinalVerdictAsync(ChatMessage message, SafetyEvaluationResult result, CancellationToken cancellationToken)
    {
        if (!result.IsAllowed || !ShouldRequestReview(result))
        {
            return SafetyVerdict.FromResult(result);
        }

        _reporter.ReportInfo($"[{Id}] Warning meets review threshold; invoking safety review agent.");
        return await RequestReviewAsync(message, result, cancellationToken).ConfigureAwait(false);
    }








    /// <summary>
    ///     Determines whether a warning should be escalated to the safety review agent.
    ///     High or critical severity always triggers review; otherwise the score must meet the threshold.
    /// </summary>
    private bool ShouldRequestReview(SafetyEvaluationResult result)
    {
        if (result.HighestSeverity == SafetySeverity.None)
        {
            return false;
        }

        if (result.HighestSeverity is SafetySeverity.High or SafetySeverity.Critical)
        {
            return true;
        }

        return result.TotalScore >= _options.WarningEscalationScoreThreshold;
    }








    /// <summary>
    ///     Stamps the canonical safety metadata keys onto the message.
    /// </summary>
    /// <param name="message">The message to tag.</param>
    /// <param name="verdict">The final safety verdict.</param>
    private static void StampSafetyMetadata(ChatMessage message, SafetyVerdict verdict)
    {
        message.AdditionalProperties ??= new();

        message.AdditionalProperties[SentinelChatMessageExtensions.SafetyResultKey] = verdict.ActionString;
        message.AdditionalProperties[SentinelChatMessageExtensions.SafetyVerdictKey] = verdict.IsAllowed.ToString();
        message.AdditionalProperties[SentinelChatMessageExtensions.SafetyScoreKey] = verdict.TotalScore;
        message.AdditionalProperties[SentinelChatMessageExtensions.SafetySeverityKey] = verdict.HighestSeverity.ToString();

        // Backward-compatible lowercase keys retained for existing consumers/tests.
        message.AdditionalProperties["safetyResult"] = verdict.ActionString;
        message.AdditionalProperties["safetyScore"] = verdict.TotalScore;
    }








    /// <summary>
    ///     Yields an operator-facing blocked response using the configured message or a sensible fallback.
    /// </summary>
    private async ValueTask YieldBlockedResponseAsync(IWorkflowContext context, SafetyVerdict verdict, CancellationToken cancellationToken)
    {
        string responseText = _options.BlockedResponseMessage is { Length: > 0 } ? _options.BlockedResponseMessage : $"The request was blocked by the safety system: {verdict.Summary}";

        ChatMessage blockedResponse = new(ChatRole.Assistant, responseText);
        blockedResponse.AdditionalProperties ??= new();
        blockedResponse.AdditionalProperties[SentinelChatMessageExtensions.SafetyResultKey] = "blocked";
        blockedResponse.AdditionalProperties[SentinelChatMessageExtensions.SafetyVerdictKey] = bool.FalseString;
        blockedResponse.AdditionalProperties[SentinelChatMessageExtensions.SafetyScoreKey] = verdict.TotalScore;
        blockedResponse.AdditionalProperties[SentinelChatMessageExtensions.SafetySeverityKey] = verdict.HighestSeverity.ToString();

        _logger.LogDebug("[{ExecutorId}] Yielding blocked response.", Id);
        _reporter.ReportWarning($"[{Id}] Final verdict is block. Yielding blocked response to the host.");

        await context.YieldOutputAsync(blockedResponse, cancellationToken).ConfigureAwait(false);
    }








    /// <summary>
    ///     Internal, immutable representation of the final safety verdict used for metadata stamping.
    /// </summary>
    private readonly record struct SafetyVerdict(bool IsAllowed, string ActionString, int TotalScore, SafetySeverity HighestSeverity, string Summary)
    {
        public static SafetyVerdict FromResult(SafetyEvaluationResult result)
        {
            if (!result.IsAllowed)
            {
                return new SafetyVerdict(false, "blocked", result.TotalScore, result.HighestSeverity, result.Summary);
            }

            bool hasWarnings = result.RuleResults.Any(r => r.Action == SafetyAction.Warn || r.IsViolation);
            string action = hasWarnings ? "warned" : "allowed";
            return new SafetyVerdict(true, action, result.TotalScore, result.HighestSeverity, result.Summary);
        }
    }
}
