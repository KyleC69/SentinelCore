// Solution: SentinelCore
// Project:   SentinelCore.Safety
// File:         SafetyRuleEngine.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using Microsoft.Extensions.Logging;

using SentinelCore.Contracts.Abstractions;




namespace SentinelCore.Safety;





/// <summary>
///     Orchestrates the evaluation of multiple <see cref="ISafetyRule" /> instances and aggregates their results.
///     The engine processes rules sequentially, short-circuiting on block if configured, and produces
///     a combined <see cref="SafetyEvaluationResult" /> that summarizes all rule evaluations.
/// </summary>
public sealed class SafetyRuleEngine : ISafetyRuleEngine
{
    private readonly ILogger<SafetyRuleEngine> _logger;
    private readonly SafetyEngineOptions _options;
    private readonly ISystemReporter? _reporter;
    private readonly IReadOnlyList<ISafetyRule> _rules;








    /// <summary>
    ///     Initializes a new instance of the <see cref="SafetyRuleEngine" />.
    /// </summary>
    /// <param name="rules">The collection of safety rules to evaluate.</param>
    /// <param name="options">Configuration options for the engine.</param>
    /// <param name="reporter">Optional reporter used for workflow-level warnings.</param>
    /// <param name="logger">Logger for the engine.</param>
    public SafetyRuleEngine(IEnumerable<ISafetyRule> rules, SafetyEngineOptions options, ILogger<SafetyRuleEngine> logger, ISystemReporter? reporter = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        _rules = rules.ToList().AsReadOnly();
        _options = options;
        _logger = logger;
        _reporter = reporter;
    }








    /// <summary>
    ///     Evaluates all rules against the given context and returns the aggregate result.
    /// </summary>
    /// <param name="context">The evaluation context containing the messages to inspect.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The aggregate evaluation result.</returns>
    public async Task<SafetyEvaluationResult> EvaluateAsync(SafetyEvaluationContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        _logger.LogDebug("Starting safety rule evaluation with {RuleCount} rules", _rules.Count);
        _reporter?.ReportInfo("Starting safety rule engine");

        List<SafetyRuleResult> results = new(_rules.Count);

        foreach (ISafetyRule rule in _rules)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                _logger.LogTrace("Evaluating rule: {RuleName}", rule.Name);
                SafetyRuleResult result = await rule.EvaluateAsync(context, cancellationToken).ConfigureAwait(false);
                results.Add(result);

                _logger.LogDebug("Rule {RuleName} result: {Action} (Severity: {Severity})", rule.Name, result.Action, result.Severity);

                if (result.Action == SafetyAction.Block && _options.StopOnFirstBlock)
                {
                    _reporter?.ReportWarning($"[{rule.Name}] Stopping evaluation early due to block from rule: {rule.Name}");
                    break;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Rule '{RuleName}' threw an unhandled exception during evaluation", rule.Name);

                if (_options.TreatRuleErrorsAsBlocks)
                {
                    results.Add(SafetyRuleResult.Block(rule.Name, SafetySeverity.Critical, $"Rule evaluation failed with exception: {ex.Message}"));
                    break;
                }

                results.Add(SafetyRuleResult.Warn(rule.Name, SafetySeverity.Medium, $"Rule evaluation failed: {ex.Message}"));
            }
        }

        SafetyEvaluationResult aggregateResult = SafetyEvaluationResult.FromResults(results);

        _logger.LogDebug("Safety evaluation complete: IsAllowed={IsAllowed}, HighestSeverity={Severity}, Summary={Summary}", aggregateResult.IsAllowed, aggregateResult.HighestSeverity, aggregateResult.Summary);

        return aggregateResult;
    }
}