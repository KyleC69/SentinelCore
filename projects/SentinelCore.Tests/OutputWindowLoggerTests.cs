// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         OutputWindowLoggerTests.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using System.Text.RegularExpressions;

using Microsoft.Extensions.Logging;

using SentinelCore.UI.Services;




namespace SentinelCore.Tests;





[TestClass]
public sealed class OutputWindowLoggerTests
{

    [TestMethod]
    public void BeginScope_ReturnsNull()
    {
        StringWriter seam = new();
        using OutputWindowLoggerProvider provider = new(seam);
        ILogger logger = provider.CreateLogger("Test.Category");

        Assert.IsNull(logger.BeginScope("scope state"));
    }








    [TestMethod]
    public void CreateLogger_ReturnsSameInstanceForSameCategory()
    {
        StringWriter seam = new();
        using OutputWindowLoggerProvider provider = new(seam);

        ILogger first = provider.CreateLogger("Test.Category");
        ILogger second = provider.CreateLogger("Test.Category");

        Assert.AreSame(first, second);
    }








    [TestMethod]
    public void IsEnabled_ReturnsTrueForAllLevelsExceptNone()
    {
        StringWriter seam = new();
        using OutputWindowLoggerProvider provider = new(seam);
        ILogger logger = provider.CreateLogger("Test.Category");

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
    public void Log_AppendsExceptionDetailsWhenProvided()
    {
        StringWriter seam = new();
        using OutputWindowLoggerProvider provider = new(seam);
        ILogger logger = provider.CreateLogger("Test.Category");
        InvalidOperationException exception = new("pipeline stalled");

        logger.Log(LogLevel.Error, default, "classification failed", exception, (state, ex) => state);

        string output = seam.ToString();
        StringAssert.Contains(output, "classification failed");
        StringAssert.Contains(output, "System.InvalidOperationException: pipeline stalled");
    }








    [TestMethod]
    public void Log_SkipsEmptyMessageWithoutException()
    {
        StringWriter seam = new();
        using OutputWindowLoggerProvider provider = new(seam);
        ILogger logger = provider.CreateLogger("Test.Category");

        logger.Log(LogLevel.Information, default, string.Empty, exception: null, (state, ex) => state);

        Assert.AreEqual(string.Empty, seam.ToString());
    }








    [TestMethod]
    public void Log_WritesFormattedLineContainingTimestampCategoryLevelAndMessage()
    {
        StringWriter seam = new();
        using OutputWindowLoggerProvider provider = new(seam);
        ILogger logger = provider.CreateLogger("Test.Category");

        logger.Log(LogLevel.Information, default, "Signal classified successfully", exception: null, (state, ex) => state);

        string output = seam.ToString();
        StringAssert.Contains(output, "[Category]");
        StringAssert.Contains(output, "INFO:");
        StringAssert.Contains(output, "Signal classified successfully");
        StringAssert.Matches(output, new Regex(@"\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3}"));
    }
}