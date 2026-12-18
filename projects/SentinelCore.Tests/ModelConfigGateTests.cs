// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         ModelConfigGateTests.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using System.Net;
using System.Net.Sockets;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Agents;
using SentinelCore.Orchestrations.Infrastructure.Providers;
using SentinelCore.UI.Services;





namespace SentinelCore.Tests;





/// <summary>
///     Verifies the model gate's three states: blocking for chat-side failures, degraded-but-open for the
///     embedding card, and warnings for readiness findings.
/// </summary>
/// <remarks>
///     Reachability is measured against real sockets: a listening loopback port proves the available side,
///     an unused port proves the unavailable side, and the <c>OLLAMA_HOST</c> variable routes the gate to
///     both. The gate, resolver, health monitor, and preset catalog are the live classes.
/// </remarks>
[TestClass]
[DoNotParallelize]
public sealed class ModelConfigGateTests
{
    private const string OllamaHostVariable = "OLLAMA_HOST";

    private string? _previousHost;






    [TestCleanup]
    public void RestoreHostVariable()
    {
        if (_previousHost is not null)
        {
            Environment.SetEnvironmentVariable(OllamaHostVariable, _previousHost, EnvironmentVariableTarget.User);
        }
    }





    /// <summary>
    ///     Points the gate's reachability check at a host of the caller's choosing.
    /// </summary>
    private void SetHost(string host)
    {
        _previousHost ??= Environment.GetEnvironmentVariable(OllamaHostVariable, EnvironmentVariableTarget.User);
        Environment.SetEnvironmentVariable(OllamaHostVariable, host, EnvironmentVariableTarget.User);
    }





    /// <summary>
    ///     Builds the gate over real settings, a real resolver, and a real monitor.
    /// </summary>
    private static (SentinelCoreSettings Settings, ModelConfigGate Gate, EmbeddingCardHealthMonitor Monitor) Gate(SentinelCoreSettings? settings = null)
    {
        SentinelCoreSettings live = settings ?? new SentinelCoreSettings();
        EmbeddingCardHealthMonitor monitor = new(NullLogger<EmbeddingCardHealthMonitor>.Instance);
        ModelConfigGate gate = new(new ModelResolver(Options.Create(live)), monitor, null);
        return (live, gate, monitor);
    }





    /// <summary>
    ///     With no cards at all the blocking banner names the unconfigured presets.
    /// </summary>
    [TestMethod]
    public void BuildGateMessage_MissingCards_NamesTheBindings()
    {
        // Arrange
        (SentinelCoreSettings _, ModelConfigGate gate, EmbeddingCardHealthMonitor _) = Gate();

        // Act
        string message = gate.BuildGateMessage();

        // Assert
        StringAssert.Contains(message, "Model configuration is incomplete", "The banner must say what is wrong first.");
        StringAssert.Contains(message, "TheCore", "The blocking banner must name the binding the operator must configure.");
        StringAssert.Contains(message, "UtilityAgent");
    }





    /// <summary>
    ///     A reachable model service and a full card table satisfy every blocking condition.
    /// </summary>
    [TestMethod]
    public void IsConfigurationComplete_AllCardsAndReachableService_IsTrue()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelConfigGate gate, _) = Gate();
        TestModelCards.BindEveryPreset(settings);
        using TcpListener listener = StartListener();
        SetHost($"http://127.0.0.1:{Port(listener)}");

        // Act
        bool complete = gate.IsConfigurationComplete;

        // Assert
        Assert.IsTrue(complete, "A configured preset table and a reachable service must open the gate.");
        Assert.IsEmpty(gate.BuildGateMessage(), "A satisfied gate builds no banner.");
    }





    /// <summary>
    ///     Cards alone do not open the gate: the model service must be reachable.
    /// </summary>
    [TestMethod]
    public void IsConfigurationComplete_UnreachableService_False()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelConfigGate gate, _) = Gate();
        TestModelCards.BindEveryPreset(settings);
        SetHost("http://127.0.0.1:1");

        // Act
        bool complete = gate.IsConfigurationComplete;

        // Assert
        Assert.IsFalse(complete, "An unreachable model service blocks agent execution even with every card configured.");
        StringAssert.Contains(gate.BuildGateMessage(), "not available", "The banner must name the service failure before anything else.");
    }





    /// <summary>
    ///     Reachability without cards still blocks: the gate reports missing configuration.
    /// </summary>
    [TestMethod]
    public void IsConfigurationComplete_MissingCards_False()
    {
        // Arrange
        (SentinelCoreSettings _, ModelConfigGate gate, _) = Gate();
        using TcpListener listener = StartListener();
        SetHost($"http://127.0.0.1:{Port(listener)}");

        // Act
        bool complete = gate.IsConfigurationComplete;

        // Assert
        Assert.IsFalse(complete, "Missing cards block execution even when the service is reachable.");
    }





    /// <summary>
    ///     No embedding card at all is degradation, before any vector has even been attempted.
    /// </summary>
    [TestMethod]
    public void IsEmbeddingDegraded_NoEmbeddingConfigured_True()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelConfigGate gate, EmbeddingCardHealthMonitor _) = Gate();
        TestModelCards.BindEveryPreset(settings);

        // Act
        bool degraded = gate.IsEmbeddingDegraded;

        // Assert
        Assert.IsTrue(degraded, "Without the embedding card the vector capabilities are absent.");
        StringAssert.Contains(gate.BuildDegradationMessage(), "No embedding card is configured", "The degradation must say why.");
    }





    /// <summary>
    ///     A configured card whose health is merely unknown is not yet degraded: degradation is
    ///     evidence-driven, so an untried card is not reported as broken.
    /// </summary>
    [TestMethod]
    public void IsEmbeddingDegraded_CardPresentBeforeFirstUse_False()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelConfigGate gate, EmbeddingCardHealthMonitor _) = Gate();
        settings.EmbeddingModel = TestModelCards.OllamaCard("mxbai-embed-large:latest");

        // Act
        bool degraded = gate.IsEmbeddingDegraded;

        // Assert
        Assert.IsFalse(degraded, "An untried card is unknown, not degraded; the first real attempt provides the evidence.");
    }





    /// <summary>
    ///     A health problem is degradation regardless of the card's presence.
    /// </summary>
    [TestMethod]
    public void IsEmbeddingDegraded_HealthProblem_True()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelConfigGate gate, EmbeddingCardHealthMonitor monitor) = Gate();
        settings.EmbeddingModel = TestModelCards.OllamaCard("mxbai-embed-large:latest");
        monitor.ReportProblem("the embedding model emitted 768 components.");

        // Act
        bool degraded = gate.IsEmbeddingDegraded;

        // Assert
        Assert.IsTrue(degraded, "A health problem is exactly what the degraded state expresses.");
        StringAssert.Contains(gate.BuildDegradationMessage(), "768", "The banner must carry the operator's diagnosis.");
    }





    /// <summary>
    ///     The degradation banner must name the suspended capabilities, in capability language.
    /// </summary>
    [TestMethod]
    public void BuildDegradationMessage_NamesTheSuspendedCapabilities()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelConfigGate gate, EmbeddingCardHealthMonitor monitor) = Gate();
        settings.EmbeddingModel = TestModelCards.OllamaCard("broken-embed:latest");
        monitor.ReportProblem("the embedding endpoint is unreachable.");

        // Act
        string message = gate.BuildDegradationMessage();

        // Assert
        StringAssert.Contains(message, "vector capabilities", "The banner speaks in capabilities, not internal names.");
        StringAssert.Contains(message, "duplicate net", "The duplicate net is the headline capability loss.");
        StringAssert.Contains(message, "pattern memory");
        StringAssert.Contains(message, "knowledge retrieval");
        StringAssert.Contains(message, "context enrichment");
        StringAssert.Contains(message, "Exact-text suppression and investigation continue", "The banner must say what still works.");
    }





    /// <summary>
    ///     A healthy card builds no degradation banner.
    /// </summary>
    [TestMethod]
    public void BuildDegradationMessage_HealthyCard_ReturnsEmpty()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelConfigGate gate, EmbeddingCardHealthMonitor monitor) = Gate();
        settings.EmbeddingModel = TestModelCards.OllamaCard("mxbai-embed-large:latest");
        monitor.ReportHealthy("mxbai-embed-large:latest");

        // Act
        string message = gate.BuildDegradationMessage();

        // Assert
        Assert.IsEmpty(message, "A healthy card is not a degradation.");
    }





    /// <summary>
    ///     Unconfigured presets are enumerated through the live catalog: only genuinely cardless bindings.
    /// </summary>
    [TestMethod]
    public void UnconfiguredAgents_MissingCards_ListsExactlyThose()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelConfigGate gate, _) = Gate();
        IReadOnlyList<string> allKeys = TestModelCards.CatalogBindingKeys(settings);
        foreach (string key in allKeys)
        {
            settings.ModelCards[key] = TestModelCards.OllamaCard(key + "-model");
        }

        settings.ModelCards.Remove("TheCore");
        settings.ModelCards.Remove("UtilityAgent");

        // Act
        IReadOnlyList<string> missing = gate.UnconfiguredAgents;

        // Assert
        Assert.AreEqual(2, missing.Count, "Exactly the cardless bindings must be reported.");
        CollectionAssert.Contains(missing.ToList(), "TheCore");
        CollectionAssert.Contains(missing.ToList(), "UtilityAgent");
    }





    /// <summary>
    ///     Without a registry the gate has no warning surface to draw from.
    /// </summary>
    [TestMethod]
    public void GetReadinessWarnings_WithoutRegistry_IsEmpty()
    {
        // Arrange
        (_, ModelConfigGate gate, _) = Gate();

        // Act
        IReadOnlyList<string> warnings = gate.GetReadinessWarnings();

        // Assert
        Assert.IsEmpty(warnings, "No registry means no tool findings, not a fabricated warning.");
    }





    private static TcpListener StartListener()
    {
        TcpListener listener = new(IPAddress.Loopback, port: 0);
        listener.Start();
        return listener;
    }





    private static int Port(TcpListener listener) => ((IPEndPoint)listener.LocalEndpoint).Port;
}
