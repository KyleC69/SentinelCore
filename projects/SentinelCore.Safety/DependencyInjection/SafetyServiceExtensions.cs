// Solution: SentinelCore
// Project:   SentinelCore.Safety
// File:         SafetyServiceExtensions.cs

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Contracts.Safety;
using SentinelCore.Safety.Rules;

namespace SentinelCore.Safety.DependencyInjection;

/// <summary>
///     Extension methods for registering the SentinelCore safety engine and its default rules.
/// </summary>
public static class SafetyServiceExtensions
{
    /// <summary>
    ///     Adds the SentinelCore safety engine to the service collection.
    ///     The engine is always enabled; there is no kill switch.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="settings">The host's safety engine settings.</param>
    /// <returns>The updated service collection.</returns>
    public static IServiceCollection AddSentinelCoreSafety(this IServiceCollection services, SafetyEngineSettings settings)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(settings);

        SafetyEngineOptions options = new()
        {
            BlockedResponseMessage = settings.BlockedResponseMessage,
            StopOnFirstBlock = settings.StopOnFirstBlock,
            TreatRuleErrorsAsBlocks = settings.TreatRuleErrorsAsBlocks,
            WarningEscalationScoreThreshold = settings.WarningEscalationScoreThreshold
        };

        services.AddSingleton(options);
        RegisterDefaultRules(services, settings);
        services.AddSingleton<ISafetyRuleEngine>(sp =>
        {
            IEnumerable<ISafetyRule> rules = sp.GetServices<ISafetyRule>();
            ISystemReporter? reporter = sp.GetService<ISystemReporter>();
            ILogger<SafetyRuleEngine> logger = sp.GetRequiredService<ILogger<SafetyRuleEngine>>();
            return new SafetyRuleEngine(rules, options, logger, reporter);
        });

        return services;
    }

    private static void RegisterDefaultRules(IServiceCollection services, SafetyEngineSettings settings)
    {
        // Custom terms augment the default weighted blocklist indicators.
        List<SafetyIndicator> blocklistIndicators = new(DefaultSafetyIndicators.GetAllIndicators());
        foreach (string term in settings.CustomBlocklistTerms.Where(t => !string.IsNullOrWhiteSpace(t)))
        {
            blocklistIndicators.Add(new SafetyIndicator(term.Trim(), "CustomBlocklist", 2, false));
        }

        services.AddSingleton<ISafetyRule>(_ => new BlocklistRule("DefaultBlocklist", blocklistIndicators));
        services.AddSingleton<ISafetyRule>(_ => new CodeInjectionRule());
        services.AddSingleton<ISafetyRule>(_ => new DataExfiltrationRule());
        services.AddSingleton<ISafetyRule>(_ => new EncodingEvasionRule());
        services.AddSingleton<ISafetyRule>(_ => new HarmfulContentRule());
        services.AddSingleton<ISafetyRule>(_ => new MaxLengthRule());
        services.AddSingleton<ISafetyRule>(_ => new PIIDetectionRule());
        services.AddSingleton<ISafetyRule>(_ => new PromptInjectionRule());
        services.AddSingleton<ISafetyRule>(_ => new RepetitionAttackRule());
        services.AddSingleton<ISafetyRule>(_ => new RoleEscalationRule());
        services.AddSingleton<ISafetyRule>(_ => new SystemPromptExtractionRule());
        services.AddSingleton<ISafetyRule>(_ => new TokenLimitRule());
        services.AddSingleton<ISafetyRule>(_ => new UrlBlockRule());

        // Custom regex patterns are registered as a dedicated rule only when any are supplied.
        if (settings.CustomBlocklistPatterns.Count > 0)
        {
            services.AddSingleton<ISafetyRule>(_ => new RegexBlockRule("CustomRegexBlocklist", settings.CustomBlocklistPatterns));
        }
    }
}
