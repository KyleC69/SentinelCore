// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         CaseStatusRouterExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  121315



using System.Globalization;

using SentinelCore.CaseFlowEngine.Lifecycle;
using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Cfe;
using SentinelCore.Contracts.Safety;
using SentinelCore.Orchestrations.Models;
using SentinelCore.Safety;

using SentinelChatMessageExtensions = SentinelCore.Orchestrations.Models.ChatMessageExtensions;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     Reads the safety metadata stamped by the safety gate and advances the case status accordingly.
///     When no <see cref="WorkFlowStateKeys.CASE_ID" /> is present — for example on the direct-answer chat path —
///     the executor is a no-op and simply forwards the message.
/// </summary>
/// <param name="engine">The case flow engine that owns case status transitions.</param>
/// <param name="options">Runtime safety options that define warning escalation thresholds.</param>
/// <param name="reporter">The system reporter used for logging and event publishing.</param>
/// <exception cref="ArgumentNullException">
///     Thrown when <paramref name="engine" />, <paramref name="options" />, or <paramref name="reporter" /> is
///     <see langword="null" />.
/// </exception>
[YieldsOutput(typeof(ChatMessage))]
public sealed partial class CaseStatusRouterExecutor(ICaseFlowEngine engine, SafetyEngineOptions options, ISystemReporter reporter) : Executor<ChatMessage, ChatMessage>("CaseStatusRouterExecutor")
{
    private readonly ICaseFlowEngine _engine = engine ?? throw new ArgumentNullException(nameof(engine));
    private readonly SafetyEngineOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly ISystemReporter _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));








    /// <summary>
    ///     Reads the safety result from the message metadata, maps it to the appropriate <see cref="CaseStatus" />,
    ///     and advances the case when a case id is available in shared state.
    /// </summary>
    /// <param name="message">The message carrying safety metadata.</param>
    /// <param name="context">The workflow context used to read shared state.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The incoming message, forwarded unchanged.</returns>
    public override async ValueTask<ChatMessage> HandleAsync(ChatMessage message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(context);

        int? caseId = await GetCaseIdAsync(context, cancellationToken).ConfigureAwait(false);
        if (caseId is null)
        {
            _reporter.ReportInfo($"[{Id}] No case id in shared state; skipping case-status routing.");
            return message;
        }

        CaseStatus? targetStatus = ResolveTargetStatus(message);
        if (targetStatus.HasValue)
        {
            _reporter.ReportInfo($"[{Id}] Advancing case {caseId.Value} to status {targetStatus.Value} based on safety metadata.");
            await _engine.AdvanceCaseAsync(caseId.Value, targetStatus.Value, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            _reporter.ReportInfo($"[{Id}] Safety metadata indicates no case-status transition is required for case {caseId.Value}.");
        }

        return message;
    }








    /// <summary>
    ///     Reads the case id from shared workflow state, returning <see langword="null" /> when absent or invalid.
    /// </summary>
    private static async ValueTask<int?> GetCaseIdAsync(IWorkflowContext context, CancellationToken cancellationToken)
    {
        int caseId = await context.ReadStateAsync<int>(WorkFlowStateKeys.CASE_ID, "SharedState", cancellationToken).ConfigureAwait(false);
        return caseId is > 0 ? caseId : null;
    }








    /// <summary>
    ///     Reads the cumulative safety score from the message metadata, defaulting to zero when absent or malformed.
    /// </summary>
    private static int GetSafetyScore(ChatMessage message)
    {
        if (message.AdditionalProperties is null)
        {
            return 0;
        }

        if (message.AdditionalProperties.TryGetValue(SentinelChatMessageExtensions.SafetyScoreKey, out object? scoreValue) && scoreValue is not null)
        {
            if (scoreValue is int intValue)
            {
                return intValue;
            }

            if (int.TryParse(scoreValue.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                return parsed;
            }
        }

        return 0;
    }








    /// <summary>
    ///     Reads the highest safety severity from the message metadata, defaulting to <see cref="SafetySeverity.None" />.
    /// </summary>
    private static SafetySeverity GetSafetySeverity(ChatMessage message)
    {
        if (message.AdditionalProperties is null)
        {
            return SafetySeverity.None;
        }

        if (message.AdditionalProperties.TryGetValue(SentinelChatMessageExtensions.SafetySeverityKey, out object? severityValue) && severityValue is not null)
        {
            if (severityValue is SafetySeverity severity)
            {
                return severity;
            }

            if (Enum.TryParse<SafetySeverity>(severityValue.ToString(), true, out SafetySeverity parsed))
            {
                return parsed;
            }
        }

        return SafetySeverity.None;
    }








    /// <summary>
    ///     Infers the safety action from the legacy boolean verdict when the canonical action is absent.
    /// </summary>
    private static SafetyAction InferFromVerdict(ChatMessage message)
    {
        string? verdict = message.GetMetaTagByKey(SentinelChatMessageExtensions.SafetyVerdictKey);
        if (string.Equals(verdict, bool.TrueString, StringComparison.OrdinalIgnoreCase))
        {
            return SafetyAction.Allow;
        }

        if (string.Equals(verdict, bool.FalseString, StringComparison.OrdinalIgnoreCase))
        {
            return SafetyAction.Block;
        }

        // No verdict recorded; treat as allowed so the router never invents a status transition.
        return SafetyAction.Allow;
    }








    /// <summary>
    ///     Resolves the target case status based on the safety metadata associated with the provided message.
    /// </summary>
    /// <param name="message">The <see cref="ChatMessage" /> containing safety metadata to evaluate.</param>
    /// <returns>
    ///     The <see cref="CaseStatus" /> to transition the case to, or <see langword="null" /> if no transition is required.
    /// </returns>
    private CaseStatus? ResolveTargetStatus(ChatMessage message)
    {
        message.AdditionalProperties ??= new();

        // Prefer the canonical action string when present; fall back to the boolean verdict for compatibility.
        SafetyAction action = TryGetSafetyAction(message);
        int score = GetSafetyScore(message);
        SafetySeverity severity = GetSafetySeverity(message);

        return action switch
        {
                SafetyAction.Block => CaseStatus.Blocked,
                SafetyAction.Warn when severity is SafetySeverity.High or SafetySeverity.Critical => CaseStatus.Escalated,
                SafetyAction.Warn when score >= _options.WarningEscalationScoreThreshold => CaseStatus.Escalated,
                SafetyAction.Warn => CaseStatus.AwaitingInput,
                _ => null
        };
    }








    /// <summary>
    ///     Reads the safety action from the message metadata, falling back to the boolean verdict if necessary.
    /// </summary>
    private static SafetyAction TryGetSafetyAction(ChatMessage message)
    {
        if (message.AdditionalProperties is null)
        {
            return InferFromVerdict(message);
        }

        if (message.AdditionalProperties.TryGetValue(SentinelChatMessageExtensions.SafetyResultKey, out object? actionValue) && actionValue is not null)
        {
            string actionText = actionValue.ToString() ?? string.Empty;
            if (Enum.TryParse<SafetyAction>(actionText, true, out SafetyAction parsed))
            {
                return parsed;
            }
        }

        return InferFromVerdict(message);
    }
}
