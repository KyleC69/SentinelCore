// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         RuntimeSettingsValidators.cs
// Author: Kyle L. Crowder
// Build Num:  121510



using Microsoft.Extensions.Options;

using SentinelCore.Contracts.Contracts;
using SentinelCore.Safety;
using SentinelCore.Security;




namespace SentinelCore.Orchestrations.Infrastructure.Settings;





/// <summary>
///     Validates the model catalog: every profile the catalog can serve must be complete, and
///     tuning values must be inside the ranges the providers accept.
/// </summary>
public sealed class ModelCatalogOptionsValidator
{



    private static void ValidateProfiles(Dictionary<string, ModelProfile> profiles, string group, List<string> failures)
    {
        foreach ((string key, ModelProfile? profile) in profiles)
        {
            if (profile is null)
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(profile.Endpoint))
            {
                failures.Add($"{group}.{key}.Endpoint is required.");
            }

            if (string.IsNullOrWhiteSpace(profile.ModelId))
            {
                failures.Add($"{group}.{key}.ModelId is required.");
            }

            if (profile.Temperature is < 0 or > 2)
            {
                failures.Add($"{group}.{key}.Temperature must be between 0 and 2.");
            }

            if (profile.TopP is < 0 or > 1)
            {
                failures.Add($"{group}.{key}.TopP must be between 0 and 1.");
            }

            if (profile.MaxOutputTokens is <= 0)
            {
                failures.Add($"{group}.{key}.MaxOutputTokens must be greater than 0.");
            }
        }
    }
}





/// <summary>
///     Validates the orchestration budgets: a non-positive budget would make a run or an agent
///     call expire immediately.
/// </summary>
public sealed class OrchestrationOptionsValidator : IValidateOptions<OrchestrationOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, OrchestrationOptions options)
    {
        List<string> failures = [];

        Check(options.AgentCallTimeoutMinutes, nameof(options.AgentCallTimeoutMinutes), failures);
        Check(options.AgentInitializationTimeoutMinutes, nameof(options.AgentInitializationTimeoutMinutes), failures);
        Check(options.ClassificationTimeoutMinutes, nameof(options.ClassificationTimeoutMinutes), failures);
        Check(options.ExecutionTimeoutMinutes, nameof(options.ExecutionTimeoutMinutes), failures);
        Check(options.RunShutdownTimeoutSeconds, nameof(options.RunShutdownTimeoutSeconds), failures);
        Check(options.RunStartupTimeoutMinutes, nameof(options.RunStartupTimeoutMinutes), failures);
        Check(options.SubWorkflowTimeoutMinutes, nameof(options.SubWorkflowTimeoutMinutes), failures);

        return failures.Count > 0 ? ValidateOptionsResult.Fail(failures) : ValidateOptionsResult.Success;
    }








    private static void Check(int value, string property, List<string> failures)
    {
        if (value <= 0)
        {
            failures.Add($"{property} must be greater than 0.");
        }
    }
}





/// <summary>
///     Validates the RAG search options: a negative result count or an out-of-range threshold
///     would silently disable or over-inject context.
/// </summary>
public sealed class RagSearchOptionsValidator : IValidateOptions<RagSearchOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, RagSearchOptions options)
    {
        List<string> failures = [];

        if (options.MaxResults < 1)
        {
            failures.Add("MaxResults must be at least 1.");
        }

        if (options.MaxContextSize < 1)
        {
            failures.Add("MaxContextSize must be at least 1.");
        }

        if (options.RelevanceThreshold is < 0 or > 1)
        {
            failures.Add("RelevanceThreshold must be between 0 and 1.");
        }

        return failures.Count > 0 ? ValidateOptionsResult.Fail(failures) : ValidateOptionsResult.Success;
    }
}





/// <summary>
///     Validates the safety engine options.
/// </summary>
public sealed class SafetyEngineOptionsValidator : IValidateOptions<SafetyEngineOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, SafetyEngineOptions options)
    {
        List<string> failures = [];

        if (options.WarningEscalationScoreThreshold < 0)
        {
            failures.Add("WarningEscalationScoreThreshold cannot be negative.");
        }

        return failures.Count > 0 ? ValidateOptionsResult.Fail(failures) : ValidateOptionsResult.Success;
    }
}





/// <summary>
///     Validates the provenance options. These are trust-boundary values, so an unusable value is
///     rejected rather than silently accepted.
/// </summary>
public sealed class SentinelSecurityOptionsValidator : IValidateOptions<SentinelSecurityOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, SentinelSecurityOptions options)
    {
        List<string> failures = [];

        if (options.MaxReplayCacheSize < 1)
        {
            failures.Add("MaxReplayCacheSize must be at least 1.");
        }

        if (options.TimestampTolerance <= TimeSpan.Zero)
        {
            failures.Add("TimestampTolerance must be greater than zero.");
        }

        if (string.IsNullOrWhiteSpace(options.QuarantineDirectory))
        {
            failures.Add("QuarantineDirectory is required.");
        }

        return failures.Count > 0 ? ValidateOptionsResult.Fail(failures) : ValidateOptionsResult.Success;
    }
}





/// <summary>
///     Validates the domain knowledge options.
/// </summary>
public sealed class DomainKnowledgeOptionsValidator : IValidateOptions<DomainKnowledgeOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, DomainKnowledgeOptions options)
    {
        List<string> failures = [];

        if (options.MaxResults < 1)
        {
            failures.Add("MaxResults must be at least 1.");
        }

        if (options.RelevanceThreshold is < 0 or > 1)
        {
            failures.Add("RelevanceThreshold must be between 0 and 1.");
        }

        if (options.KeywordsPerPage < 1)
        {
            failures.Add("KeywordsPerPage must be at least 1.");
        }

        return failures.Count > 0 ? ValidateOptionsResult.Fail(failures) : ValidateOptionsResult.Success;
    }
}





/// <summary>
///     Validates the signal whitelist options used by the whitelist facility.
/// </summary>
public sealed class SignalWhitelistOptionsValidator : IValidateOptions<SignalWhitelistOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, SignalWhitelistOptions options)
    {
        List<string> failures = [];

        if (options.SimilarityThreshold is < 0 or > 1)
        {
            failures.Add("SimilarityThreshold must be between 0 and 1.");
        }

        if (string.IsNullOrWhiteSpace(options.EmbeddingEndpoint))
        {
            failures.Add("EmbeddingEndpoint is required.");
        }

        if (string.IsNullOrWhiteSpace(options.EmbeddingModelId))
        {
            failures.Add("EmbeddingModelId is required.");
        }

        return failures.Count > 0 ? ValidateOptionsResult.Fail(failures) : ValidateOptionsResult.Success;
    }
}
