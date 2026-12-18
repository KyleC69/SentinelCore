// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         SettingsWhitelistTests.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using SentinelCore.Orchestrations.Infrastructure.Settings;
using SentinelCore.UI.ViewModels;





namespace SentinelCore.Tests;





/// <summary>
///     Verifies the Signal Whitelist section of the Settings page against the real runtime
///     settings pipeline and the page-to-view-model binding contract.
/// </summary>
/// <remarks>
///     Every test runs the live <see cref="SettingsViewModel" /> over a real
///     <see cref="RuntimeSettingsService" />, the JSON store, and the section validators on a
///     temporary document, so a binding, mapping, or validation break fails here rather than on
///     an operator's screen.
/// </remarks>
[TestClass]
public sealed class SettingsWhitelistTests
{



    /// <summary>
    ///     The page must show the whitelist options exactly as the document in force carries them.
    /// </summary>
    [TestMethod]
    public void Load_SignalWhitelistSection_MapsOptionsOntoPageProperties()
    {
        // Arrange
        string settingsPath = NewSettingsPath();
        try
        {
            File.WriteAllText(settingsPath, """{ "SignalWhitelist": { "Enabled": false, "OperatorIdentity": "DeskTwo", "SimilarityThreshold": 0.8 } }""");
            using SettingsHarness harness = new(settingsPath);
            SettingsViewModel viewModel = harness.CreateViewModel();

            // Act
            viewModel.Load();

            // Assert
            Assert.IsFalse(viewModel.WhitelistEnabled, "A disabled whitelist section must be shown as disabled.");
            Assert.AreEqual("DeskTwo", viewModel.WhitelistOperatorIdentity);
            Assert.AreEqual(0.8, viewModel.WhitelistSimilarityThreshold);
        }
        finally
        {
            DeleteDirectoryQuietly(settingsPath);
        }
    }





    /// <summary>
    ///     Whitelist edits must survive the round trip: validated, written to the document, and
    ///     republished through the reloaded configuration.
    /// </summary>
    [TestMethod]
    public void Save_WhitelistEdits_PersistAndRepublishThroughConfiguration()
    {
        // Arrange
        string settingsPath = NewSettingsPath();
        try
        {
            File.WriteAllText(settingsPath, "{}");
            using SettingsHarness harness = new(settingsPath);
            SettingsViewModel viewModel = harness.CreateViewModel();
            viewModel.Load();
            viewModel.WhitelistEnabled = false;
            viewModel.WhitelistOperatorIdentity = "NightShift";
            viewModel.WhitelistSimilarityThreshold = 0.95;

            // Act
            viewModel.SaveCommand.Execute(null);

            // Assert
            Assert.IsTrue(viewModel.ShowResult, "The page must surface the save outcome.");
            Assert.AreEqual("Settings saved.", viewModel.ResultMessage);

            // The values in force must match the edits, not the values that were loaded.
            SettingsViewModel reader = harness.CreateViewModel();
            reader.Load();
            Assert.IsFalse(reader.WhitelistEnabled, "The reloaded configuration must publish the saved Enabled value.");
            Assert.AreEqual("NightShift", reader.WhitelistOperatorIdentity);
            Assert.AreEqual(0.95, reader.WhitelistSimilarityThreshold);

            // The persisted document must carry the same section.
            using JsonDocument persisted = JsonDocument.Parse(File.ReadAllText(settingsPath));
            JsonElement whitelist = persisted.RootElement.GetProperty("SignalWhitelist");
            Assert.IsFalse(whitelist.GetProperty("Enabled").GetBoolean());
            Assert.AreEqual("NightShift", whitelist.GetProperty("OperatorIdentity").GetString());
            Assert.AreEqual(0.95, whitelist.GetProperty("SimilarityThreshold").GetDouble());
        }
        finally
        {
            DeleteDirectoryQuietly(settingsPath);
        }
    }





    /// <summary>
    ///     An out-of-range similarity threshold is rejected by the whitelist validator, and a
    ///     rejected save must leave the previous values in force both on disk and in configuration.
    /// </summary>
    [TestMethod]
    public void Save_SimilarityThresholdOutOfRange_RejectsAndLeavesPreviousValuesInForce()
    {
        // Arrange
        string settingsPath = NewSettingsPath();
        try
        {
            const string OriginalDocument = """{ "SignalWhitelist": { "Enabled": true, "OperatorIdentity": "DayShift", "SimilarityThreshold": 0.8 } }""";
            File.WriteAllText(settingsPath, OriginalDocument);
            using SettingsHarness harness = new(settingsPath);
            SettingsViewModel viewModel = harness.CreateViewModel();
            viewModel.Load();
            viewModel.WhitelistEnabled = false;
            viewModel.WhitelistSimilarityThreshold = 1.5;

            // Act
            viewModel.SaveCommand.Execute(null);

            // Assert
            Assert.IsTrue(viewModel.ShowResult, "The page must surface the rejection.");
            StringAssert.Contains(viewModel.ResultMessage, "SimilarityThreshold must be between 0 and 1.");

            // A rejected save writes nothing and leaves the previous values in force.
            Assert.AreEqual(OriginalDocument, File.ReadAllText(settingsPath), "A rejected save must not touch the document on disk.");
            SettingsViewModel reader = harness.CreateViewModel();
            reader.Load();
            Assert.IsTrue(reader.WhitelistEnabled, "The configuration in force must not change on a rejected save.");
            Assert.AreEqual("DayShift", reader.WhitelistOperatorIdentity);
            Assert.AreEqual(0.8, reader.WhitelistSimilarityThreshold);
        }
        finally
        {
            DeleteDirectoryQuietly(settingsPath);
        }
    }





    /// <summary>
    ///     The validator bounds are inclusive: thresholds of exactly zero and exactly one are accepted.
    /// </summary>
    [TestMethod]
    public void Save_SimilarityThresholdBoundaryValues_AreAccepted()
    {
        // Arrange
        string settingsPath = NewSettingsPath();
        try
        {
            using SettingsHarness harness = new(settingsPath);
            SettingsViewModel viewModel = harness.CreateViewModel();
            viewModel.Load();

            // Act
            viewModel.WhitelistSimilarityThreshold = 0d;
            viewModel.SaveCommand.Execute(null);

            // Assert
            Assert.AreEqual("Settings saved.", viewModel.ResultMessage, "The minimum bound (0) must be accepted.");

            // Act
            viewModel.WhitelistSimilarityThreshold = 1d;
            viewModel.SaveCommand.Execute(null);

            // Assert
            Assert.AreEqual("Settings saved.", viewModel.ResultMessage, "The maximum bound (1) must be accepted.");

            SettingsViewModel reader = harness.CreateViewModel();
            reader.Load();
            Assert.AreEqual(1d, reader.WhitelistSimilarityThreshold);
        }
        finally
        {
            DeleteDirectoryQuietly(settingsPath);
        }
    }





    /// <summary>
    ///     Every data binding on the Settings page must resolve to a public SettingsViewModel
    ///     property; a binding without a property is a silent runtime failure on the page.
    /// </summary>
    [TestMethod]
    public void SettingsPage_BindingPaths_ResolveOnSettingsViewModel()
    {
        // Arrange
        string pagePath = FindSourceFile("projects", "SentinelCore.UI", "Views", "SettingsPage.xaml");
        string xaml = File.ReadAllText(pagePath);

        // Act
        string[] boundProperties = Regex.Matches(xaml, @"\{Binding\s+([A-Za-z_][A-Za-z0-9_]*)")
            .Select(match => match.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        // Assert
        List<string> unresolved = boundProperties
            .Where(name => typeof(SettingsViewModel).GetProperty(name, BindingFlags.Public | BindingFlags.Instance) is null)
            .ToList();

        Assert.AreEqual(0, unresolved.Count, $"SettingsPage.xaml binds properties that SettingsViewModel does not have: {string.Join(", ", unresolved)}.");
    }





    /// <summary>
    ///     The composition a settings test uses: the host's own registration with an explicit
    ///     document path and the configuration built from the same file.
    /// </summary>
    private sealed class SettingsHarness(string settingsPath) : IDisposable
    {
        private readonly ServiceProvider _provider = BuildProvider(settingsPath);





        public SettingsViewModel CreateViewModel()
        {
            return new(_provider.GetRequiredService<RuntimeSettingsService>(), NullLogger<SettingsViewModel>.Instance);
        }





        private static ServiceProvider BuildProvider(string settingsPath)
        {
            IConfigurationRoot configuration = new ConfigurationBuilder()
                .AddRuntimeSettingsFile(settingsPath)
                .Build();

            ServiceCollection services = new();
            services.AddLogging();
            services.AddRuntimeSettings(settingsPath);
            services.AddSingleton<IConfiguration>(configuration);

            return services.BuildServiceProvider();
        }





        public void Dispose()
        {
            _provider.Dispose();
        }
    }





    private static string NewSettingsPath()
    {
        string directory = Path.Combine(Path.GetTempPath(), "SentinelCore", "SettingsWhitelistTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        return Path.Combine(directory, "runtime-settings.json");
    }





    private static void DeleteDirectoryQuietly(string settingsPath)
    {
        string? directory = Path.GetDirectoryName(settingsPath);

        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
        {
            return;
        }

        try
        {
            Directory.Delete(directory, true);
        }
        catch (IOException)
        {
        }
    }





    private static string FindSourceFile(params string[] segments)
    {
        DirectoryInfo directory = new(AppContext.BaseDirectory);

        for (int depth = 0; depth < 10; depth++)
        {
            string candidate = Path.Combine([directory.FullName, .. segments]);

            if (File.Exists(candidate))
            {
                return candidate;
            }

            if (directory.Parent is null)
            {
                break;
            }

            directory = directory.Parent;
        }

        Assert.Fail($"Could not locate '{string.Join('\\', segments)}' above '{AppContext.BaseDirectory}'.");
        return string.Empty;
    }
}
