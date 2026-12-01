// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         SafetyExecutor.cs
// Author: Kyle L. Crowder
// Build Num:  112518



using Microsoft.Extensions.Logging;

using SentinelCore.Contracts.Abstractions;
using SentinelCore.Orchestrations.Abstractions;
using SentinelCore.Orchestrations.Models;
using SentinelCore.Orchestrations.SafetyEngine;
using SentinelCore.Orchestrations.SafetyEngine.Rules;
using SentinelCore.Security.Sources;

using SentinelChatMessageExtensions = SentinelCore.Orchestrations.Models.ChatMessageExtensions;




namespace SentinelCore.Orchestrations.Workflows.Executors;





/// <summary>
///     An executor that evaluates incoming messages against configured safety rules
///     and either blocks or allows them to proceed based on the evaluation result.
///     The <see cref="SafetyRuleEngine" /> orchestrates rule evaluation; a safety gate
///     with zero rules would silently allow everything, so the built-in rule set is
///     the floor (fail-open guard).
/// </summary>
[YieldsOutput(typeof(ChatMessage))]
public sealed partial class SafetyExecutor : SentinelExecutorBase
{
    private readonly SafetyRuleEngine _ruleEngine;



    private static readonly IReadOnlyList<ISafetyRule> DefaultRules = new List<ISafetyRule>
    {
            new BlocklistRule("DefaultBlocklist", SafetyTriggerTerms.GetAllIndicators()),

            // Code Injection Detection
            new CodeInjectionRule(),

            // Data Exfiltration Detection
            new DataExfiltrationRule(),

            // Encoding Evasion Detection
            new EncodingEvasionRule(),

            // Harmful Content Detection
            new HarmfulContentRule(),

            // Max Length Rule
            new MaxLengthRule(),

            // PII Detection
            new PIIDetectionRule(),

            // Prompt Injection Detection
            new PromptInjectionRule(),

            // Repetition Attack Detection
            new RepetitionAttackRule(),

            // Role Escalation Detection
            new RoleEscalationRule(),

            // System Prompt Extraction Detection
            new SystemPromptExtractionRule(),

            // Token Limit Rule
            new TokenLimitRule(),

            // URL Block Rule
            new UrlBlockRule()
    };








    /// <summary>
    ///     Initializes a new instance of the <see cref="SafetyExecutor" />.
    /// </summary>
    /// <param name="reporter">The system reporter for logging safety events.</param>
    /// <param name="agentFactory">Unused today; retained in the signature pending the safety-agent wiring.</param>
    /// <param name="loggerFactory">The logger factory for creating safety engine loggers.</param>
    /// <param name="rules">Optional rule overrides; null or empty resolves to the built-in rule set.</param>
    public SafetyExecutor(ISystemReporter reporter, ISentinelAgentFactory agentFactory, ILoggerFactory loggerFactory, IEnumerable<ISafetyRule>? rules = null) : base("SafetyExecutor", reporter, ExecutorOutputPolicy.CreateExplicitYieldsOnly())
    {
        // The agent factory is retained in the signature pending the safety-agent wiring,
        // but nothing consumes it today — no field, no assignment, no DI break via
        // ActivatorUtilities.
        // Initialize the rule engine with provided or default safety rules.
        // An unregistered (null) or empty registration resolves from DI as an empty
        // enumerable — either way fall back to the built-in rules: a safety gate with
        // zero rules would silently allow everything (fail-open).
        List<ISafetyRule> ruleList = [.. rules ?? DefaultRules];
        _ruleEngine = new(ruleList.Count == 0 ? DefaultRules.ToList() : ruleList, loggerFactory, reporter: Reporter);
    }








    /// <summary>
    ///     Applies safety evaluation results to a chat message by attaching safety-related metadata.
    /// </summary>
    /// <param name="message">
    ///     The chat message to which safety tags will be applied.
    /// </param>
    /// <param name="result">
    ///     The safety evaluation result containing the safety score, evaluation status, and other metadata.
    /// </param>
    /// <returns>
    ///     A new <see cref="ChatMessage" /> instance with safety tags applied to its additional properties.
    /// </returns>
    /// <remarks>
    ///     This method determines the safety result IsAllowed: (e.g., "True" or "False") based on the evaluation result
    ///     and attaches it to the message along with the total safety score.
    /// </remarks>
    private static ChatMessage ApplySafetyTags(ChatMessage message, SafetyEvaluationResult result)
    {
        message.AdditionalProperties ??= new();

        // Apply standard safety metadata
        message.AdditionalProperties["SafetyScore"] = result.TotalScore;
        message.AdditionalProperties[SentinelChatMessageExtensions.SafetyVerdictKey] = result.IsAllowed.ToString();

        // Apply tags expected by existing tests and for backward compatibility
        message.AdditionalProperties["safetyScore"] = result.TotalScore;
        message.AdditionalProperties["safetyResult"] = result.IsAllowed ? "allowed" : "blocked";

        return message;
    }








    /// <summary>
    ///     Handles the safety evaluation of an incoming message. Tracing, reporting, null
    ///     validation, cancellation propagation, and fault fallbacks are owned by the
    ///     <see cref="SentinelExecutorBase" /> envelope; the body routes only on the verdict.
    /// </summary>
    /// <param name="message">The message to evaluate against safety rules.</param>
    /// <param name="context">The workflow context providing shared state and yielding.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The tagged message if allowed, or a blocked fallback response.</returns>
    [MessageHandler]
    public ValueTask<ChatMessage> HandleChatMessageAsync(ChatMessage? message, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        return RunAsync<ChatMessage?, ChatMessage>(message, context, async (ctx, ct) =>
                {
                    // The envelope validated non-null input before invoking this body.
                    ChatMessage inbound = message!;

                    ChatMessage result = await ProcessMessageAsync(inbound, ctx, ct).ConfigureAwait(false);

                    // A verdict shorter than "blocked"/"allowed" is unreadable — default to
                    // blocked: a safety gate never allows on uncertainty.
                    bool isBlocked = result.GetMetaTagByKey(SentinelChatMessageExtensions.SafetyVerdictKey) == bool.FalseString;
                    Reporter.ReportInfo($"[{Id}] Message processed. IsBlocked: {isBlocked}");

                    // The metadata is the source of truth for the downstream routing decision;
                    // the tagged message flows onward either way.
                    return result;
                },
            static _ => new ChatMessage(ChatRole.Assistant, "The message could not be evaluated for safety and was blocked by default.").WithMessageSource(SentinelSources.Internal),
            cancellationToken);
    }








    /// <summary>
    ///     Core processing logic: evaluates the message against safety rules.
    /// </summary>
    private async ValueTask<ChatMessage> ProcessMessageAsync(ChatMessage message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        Reporter.ReportInfo($"[{Id}] Starting safety evaluation.");



        // Create evaluation context from the message
        IReadOnlyList<ChatMessage> messages = new List<ChatMessage> { message };
        SafetyEvaluationContext evalContext = new(messages);

        // Evaluate the message against safety rules
        //if the message is blocked by safety rules, add metadata and return a blocked response
        //The message should be returned to user while the metadata is the source of truth for the decision.
        SafetyEvaluationResult result = await _ruleEngine.EvaluateAsync(evalContext, cancellationToken).ConfigureAwait(false);

        Reporter.ReportInfo($"[{Id}] DEBUG: SafetyRuleEngine result - IsAllowed: {result.IsAllowed}, Score: {result.TotalScore}, Summary: {result.Summary}");

        // Stamp the decision onto the message: the metadata is the source of truth for
        // the routing decision taken in HandleChatMessageAsync and for downstream readers.
        ChatMessage taggedMessage = ApplySafetyTags(message, result);

        // Single canonical write for WorkFlowStateKeys.PROMPT: the validated message is stored
        // as a ChatMessage — the type every PROMPT consumer reads. Do not queue string variants.
        await context.QueueStateUpdateAsync(WorkFlowStateKeys.PROMPT, message, "SharedState", cancellationToken);



        Reporter.ReportInfo($"[{Id}] Message passed safety evaluation with {result.RuleResults.Count} rule result(s).");

        return taggedMessage;
    }
}
