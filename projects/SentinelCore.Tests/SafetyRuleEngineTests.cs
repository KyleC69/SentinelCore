// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         SafetyRuleEngineTests.cs

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Contracts.Safety;
using SentinelCore.Safety;
using SentinelCore.Safety.DependencyInjection;

namespace SentinelCore.Tests;

[TestClass]
public sealed class SafetyRuleEngineTests
{
    private static SafetyRuleEngine CreateEngine(IEnumerable<ISafetyRule> rules, SafetyEngineOptions? options = null)
    {
        options ??= SafetyEngineOptions.Default;
        ILoggerFactory loggerFactory = LoggerFactory.Create(b => b.AddDebug());
        return new SafetyRuleEngine(rules, options, loggerFactory.CreateLogger<SafetyRuleEngine>(), new TestSystemReporter());
    }

    private static SafetyEvaluationContext Context(string text)
    {
        return new SafetyEvaluationContext([new Microsoft.Extensions.AI.ChatMessage(Microsoft.Extensions.AI.ChatRole.User, text)]);
    }

    [TestMethod]
    public async Task EvaluateAsync_Allow_WhenNoRulesReturnViolation()
    {
        SafetyRuleEngine engine = CreateEngine([new StubRule("R1", SafetyRuleResult.Allow("R1"))]);

        SafetyEvaluationResult result = await engine.EvaluateAsync(Context("hello"));

        Assert.IsTrue(result.IsAllowed);
        Assert.AreEqual(SafetySeverity.None, result.HighestSeverity);
    }

    [TestMethod]
    public async Task EvaluateAsync_Block_WhenAnyRuleBlocks()
    {
        SafetyRuleEngine engine = CreateEngine(
        [
            new StubRule("R1", SafetyRuleResult.Allow("R1")),
            new StubRule("R2", SafetyRuleResult.Block("R2", SafetySeverity.High, "blocked")),
            new StubRule("R3", SafetyRuleResult.Allow("R3"))
        ]);

        SafetyEvaluationResult result = await engine.EvaluateAsync(Context("hello"));

        Assert.IsFalse(result.IsAllowed);
        Assert.AreEqual(SafetySeverity.High, result.HighestSeverity);
        Assert.AreEqual("R2", result.BlockingResult?.RuleName);
    }

    [TestMethod]
    public async Task EvaluateAsync_SequentialEvaluation_StopsAfterFirstBlock_WhenStopOnFirstBlock()
    {
        StubRule second = new("R2", SafetyRuleResult.Block("R2", SafetySeverity.High, "blocked"));
        StubRule third = new("R3", SafetyRuleResult.Allow("R3"));
        SafetyRuleEngine engine = CreateEngine(
        [
            new StubRule("R1", SafetyRuleResult.Allow("R1")),
            second,
            third
        ], new SafetyEngineOptions { StopOnFirstBlock = true });

        await engine.EvaluateAsync(Context("hello"));

        Assert.IsTrue(second.WasEvaluated);
        Assert.IsFalse(third.WasEvaluated);
    }

    [TestMethod]
    public async Task EvaluateAsync_ContinuesAfterBlock_WhenStopOnFirstBlockFalse()
    {
        StubRule third = new("R3", SafetyRuleResult.Allow("R3"));
        SafetyRuleEngine engine = CreateEngine(
        [
            new StubRule("R1", SafetyRuleResult.Allow("R1")),
            new StubRule("R2", SafetyRuleResult.Block("R2", SafetySeverity.High, "blocked")),
            third
        ], new SafetyEngineOptions { StopOnFirstBlock = false });

        await engine.EvaluateAsync(Context("hello"));

        Assert.IsTrue(third.WasEvaluated);
    }

    [TestMethod]
    public async Task EvaluateAsync_TreatRuleErrorsAsBlocks_ConvertsExceptionToBlock()
    {
        SafetyRuleEngine engine = CreateEngine(
        [
            new ThrowingRule("Bad"),
            new StubRule("R2", SafetyRuleResult.Allow("R2"))
        ], new SafetyEngineOptions { TreatRuleErrorsAsBlocks = true, StopOnFirstBlock = true });

        SafetyEvaluationResult result = await engine.EvaluateAsync(Context("hello"));

        Assert.IsFalse(result.IsAllowed);
        Assert.IsTrue(result.RuleResults[0].Reason.Contains("Rule evaluation failed"));
    }

    [TestMethod]
    public async Task EvaluateAsync_TreatRuleErrorsAsFalse_RecordsWarningAndContinues()
    {
        StubRule after = new("R2", SafetyRuleResult.Allow("R2"));
        SafetyRuleEngine engine = CreateEngine(
        [
            new ThrowingRule("Bad"),
            after
        ], new SafetyEngineOptions { TreatRuleErrorsAsBlocks = false, StopOnFirstBlock = false });

        SafetyEvaluationResult result = await engine.EvaluateAsync(Context("hello"));

        Assert.IsTrue(result.IsAllowed);
        Assert.AreEqual(SafetyAction.Warn, result.RuleResults[0].Action);
        Assert.IsTrue(after.WasEvaluated);
    }

    [TestMethod]
    public async Task EvaluateAsync_HonorsCancellationToken()
    {
        using CancellationTokenSource cts = new();
        SafetyRuleEngine engine = CreateEngine([new SlowRule("Slow")]);

        cts.Cancel();
        try
        {
            await engine.EvaluateAsync(Context("hello"), cts.Token);
            Assert.Fail("Expected OperationCanceledException");
        }
        catch (OperationCanceledException)
        {
            // Expected
        }
    }

    [TestMethod]
    public void AddSentinelCoreSafety_RegistersDefaultRules()
    {
        ServiceCollection services = new();
        services.AddSingleton<ISystemReporter, TestSystemReporter>();
        services.AddLogging();
        SafetyEngineSettings settings = new()
        {
            CustomBlocklistTerms = ["customterm"],
            CustomBlocklistPatterns = ["\bcustompattern\b"]
        };

        services.AddSentinelCoreSafety(settings);

        ServiceProvider provider = services.BuildServiceProvider();
        IEnumerable<ISafetyRule> rules = provider.GetServices<ISafetyRule>();

        Assert.IsTrue(rules.Any(r => r.Name == "DefaultBlocklist"));
        Assert.IsTrue(rules.Any(r => r.Name == "CustomRegexBlocklist"));
    }

    private sealed class StubRule : ISafetyRule
    {
        private readonly SafetyRuleResult _result;

        public StubRule(string name, SafetyRuleResult result)
        {
            Name = name;
            _result = result;
        }

        public string Description { get; } = "Test rule";
        public string Name { get; }
        public bool WasEvaluated { get; private set; }

        public Task<SafetyRuleResult> EvaluateAsync(SafetyEvaluationContext context, CancellationToken cancellationToken = default)
        {
            WasEvaluated = true;
            return Task.FromResult(_result);
        }
    }

    private sealed class ThrowingRule(string name) : ISafetyRule
    {
        public string Description { get; } = "Throws";
        public string Name { get; } = name;

        public Task<SafetyRuleResult> EvaluateAsync(SafetyEvaluationContext context, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("boom");
    }

    private sealed class SlowRule(string name) : ISafetyRule
    {
        public string Description { get; } = "Slow";
        public string Name { get; } = name;

        public async Task<SafetyRuleResult> EvaluateAsync(SafetyEvaluationContext context, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return SafetyRuleResult.Allow(Name);
        }
    }

    private sealed class TestSystemReporter : ISystemReporter
    {
        public void ReportDebug(string message, string memberName = "", string filePath = "", int lineNumber = 0) { }
        public void ReportError(string message, Exception? ex = null, string memberName = "", string filePath = "", int lineNumber = 0) { }
        public void ReportInfo(string message, string memberName = "", string filePath = "", int lineNumber = 0) { }
        public void ReportWarning(string message, Exception? ex = null, string memberName = "", string filePath = "", int lineNumber = 0) { }
    }
}
