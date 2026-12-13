// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         SafetyEngineRegistrationTests.cs

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using SentinelCore.Contracts.Abstractions;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Safety;
using SentinelCore.Safety.DependencyInjection;

namespace SentinelCore.Tests;

[TestClass]
public sealed class SafetyEngineRegistrationTests
{
    [TestMethod]
    public void AddSentinelCoreSafety_RegistersEngine()
    {
        ServiceCollection services = new();
        services.AddSingleton<ISystemReporter, TestSystemReporter>();
        services.AddLogging();
        SafetyEngineSettings settings = new()
        {
            StopOnFirstBlock = true,
            TreatRuleErrorsAsBlocks = true,
            WarningEscalationScoreThreshold = 10
        };

        services.AddSentinelCoreSafety(settings);

        ServiceProvider provider = services.BuildServiceProvider();
        ISafetyRuleEngine engine = provider.GetRequiredService<ISafetyRuleEngine>();

        Assert.IsNotNull(engine);
    }

    private sealed class TestSystemReporter : ISystemReporter
    {
        public void ReportDebug(string message, string memberName = "", string filePath = "", int lineNumber = 0) { }
        public void ReportError(string message, Exception? ex = null, string memberName = "", string filePath = "", int lineNumber = 0) { }
        public void ReportInfo(string message, string memberName = "", string filePath = "", int lineNumber = 0) { }
        public void ReportWarning(string message, Exception? ex = null, string memberName = "", string filePath = "", int lineNumber = 0) { }
    }
}
