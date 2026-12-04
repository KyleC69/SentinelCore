using System.Text;
using Microsoft.Extensions.Logging;
using SentinelCore.UI.Services;

namespace SentinelCore.Tests;

[TestClass]
public sealed class OutputWindowLoggerTests
{
    [TestMethod]
    public void Log_WritesFormattedLineContainingTimestampCategoryLevelAndMessage()
    {
        var seam = new StringWriter();
        using var provider = new OutputWindowLoggerProvider(seam);
        var logger = provider.CreateLogger("Test.Category");

        logger.Log(LogLevel.Information, default, "Signal classified successfully", exception: null, (state, ex) => state);

        var output = seam.ToString();
        StringAssert.Contains(output, "[Test.Category]");
        StringAssert.Contains(output, "Information:");
        StringAssert.Contains(output, "Signal classified successfully");
        StringAssert.Matches(output, new System.Text.RegularExpressions.Regex(@"\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3}"));
    }

    [TestMethod]
    public void Log_AppendsExceptionDetailsWhenProvided()
    {
        var seam = new StringWriter();
        using var provider = new OutputWindowLoggerProvider(seam);
        var logger = provider.CreateLogger("Test.Category");
        var exception = new InvalidOperationException("pipeline stalled");

        logger.Log(LogLevel.Error, default, "classification failed", exception, (state, ex) => state);

        var output = seam.ToString();
        StringAssert.Contains(output, "classification failed");
        StringAssert.Contains(output, "System.InvalidOperationException: pipeline stalled");
    }

    [TestMethod]
    public void Log_SkipsEmptyMessageWithoutException()
    {
        var seam = new StringWriter();
        using var provider = new OutputWindowLoggerProvider(seam);
        var logger = provider.CreateLogger("Test.Category");

        logger.Log(LogLevel.Information, default, string.Empty, exception: null, (state, ex) => state);

        Assert.AreEqual(string.Empty, seam.ToString());
    }

    [TestMethod]
    public void IsEnabled_ReturnsTrueForAllLevelsExceptNone()
    {
        var seam = new StringWriter();
        using var provider = new OutputWindowLoggerProvider(seam);
        var logger = provider.CreateLogger("Test.Category");

        foreach (LogLevel level in Enum.GetValues<LogLevel>())
        {
            if (level == LogLevel.None)
            {
                Assert.IsFalse(logger.IsEnabled(level), $"LogLevel.None must be disabled.");
                continue;
            }

            Assert.IsTrue(logger.IsEnabled(level), $"LogLevel.{level} must be enabled.");
        }
    }

    [TestMethod]
    public void CreateLogger_ReturnsSameInstanceForSameCategory()
    {
        var seam = new StringWriter();
        using var provider = new OutputWindowLoggerProvider(seam);

        var first = provider.CreateLogger("Test.Category");
        var second = provider.CreateLogger("Test.Category");

        Assert.AreSame(first, second);
    }

    [TestMethod]
    public void BeginScope_ReturnsNull()
    {
        var seam = new StringWriter();
        using var provider = new OutputWindowLoggerProvider(seam);
        var logger = provider.CreateLogger("Test.Category");

        Assert.IsNull(logger.BeginScope("scope state"));
    }
}
