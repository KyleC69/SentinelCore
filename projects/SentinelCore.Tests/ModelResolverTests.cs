// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         ModelResolverTests.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using Microsoft.Extensions.Options;

using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Agents;
using SentinelCore.Orchestrations.Agents.AgentPresets;





namespace SentinelCore.Tests;





/// <summary>
///     Verifies the card authority: a preset binds its card by alias, an unconfigured preset resolves
///     nothing, and a call-site profile wins.
/// </summary>
/// <remarks>
///     Cards are decisions, not defaults: the resolver must never substitute a hidden card for a missing
///     one. Every preset definition is produced by the live catalog, so these tests chase the catalog
///     rather than restating its bindings.
/// </remarks>
[TestClass]
public sealed class ModelResolverTests
{
    private static (SentinelCoreSettings Settings, ModelResolver Resolver) Resolver()
    {
        SentinelCoreSettings settings = new();
        return (settings, new ModelResolver(Options.Create(settings)));
    }





    /// <summary>
    ///     A card stored under a preset's binding alias resolves to that preset.
    /// </summary>
    [TestMethod]
    public void ResolveByPreset_BoundAlias_ReturnsCard()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelResolver resolver) = Resolver();
        AgentPresetDefinition definition = AgentPresetDefinition.FromName(AgentPreset.ClassifierAgent);
        ModelProfile card = TestModelCards.OllamaCard("classifier-model");
        settings.ModelCards[definition.ModelCardAlias!] = card;

        // Act
        ModelProfile? resolved = resolver.ResolveByPreset(definition);

        // Assert
        Assert.AreSame(card, resolved, "The preset must receive the card stored under its binding alias.");
    }





    /// <summary>
    ///     A preset without a card resolves null — a gate condition, never a hidden fallback.
    /// </summary>
    [TestMethod]
    public void ResolveByPreset_MissingCard_ReturnsNull()
    {
        // Arrange
        (SentinelCoreSettings _, ModelResolver resolver) = Resolver();
        AgentPresetDefinition definition = AgentPresetDefinition.FromName(AgentPreset.CoreAgent);

        // Act
        ModelProfile? resolved = resolver.ResolveByPreset(definition);

        // Assert
        Assert.IsNull(resolved, "An unconfigured preset must resolve null so the gate reports it, never substitute a default.");
    }





    /// <summary>
    ///     A call-site binding on the preset itself wins over the stored card.
    /// </summary>
    [TestMethod]
    public void ResolveByPreset_ExplicitPresetProfile_Wins()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelResolver resolver) = Resolver();
        AgentPresetDefinition definition = AgentPresetDefinition.FromName(AgentPreset.CoreAgent);
        ModelProfile stored = TestModelCards.OllamaCard("stored-model");
        ModelProfile explicitProfile = TestModelCards.OllamaCard("explicit-model");
        settings.ModelCards[definition.ModelCardAlias!] = stored;

        // Act
        definition.ModelProfile = explicitProfile;
        ModelProfile? resolved = resolver.ResolveByPreset(definition);

        // Assert
        Assert.AreSame(explicitProfile, resolved, "A call-site card is the most specific binding and must win.");
    }





    /// <summary>
    ///     A preset with no alias binds through its canonical agent name.
    /// </summary>
    [TestMethod]
    public void ResolveByPreset_NullAlias_FallsBackToAgentName()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelResolver resolver) = Resolver();
        AgentPresetDefinition definition = AgentPresetDefinition.FromName(AgentPreset.CoreAgent);
        definition.ModelCardAlias = null;
        ModelProfile card = TestModelCards.OllamaCard("core-model");
        settings.ModelCards[definition.AgentName] = card;

        // Act
        ModelProfile? resolved = resolver.ResolveByPreset(definition);

        // Assert
        Assert.AreSame(card, resolved, "A preset without an alias must bind by its agent name.");
    }





    /// <summary>
    ///     Binding keys are compared without casing, so an operator's key formatting cannot gate a preset.
    /// </summary>
    [TestMethod]
    public void ResolveByPreset_DifferentlyCasedKey_Resolves()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelResolver resolver) = Resolver();
        AgentPresetDefinition definition = AgentPresetDefinition.FromName(AgentPreset.ClassifierAgent);
        ModelProfile card = TestModelCards.OllamaCard("classifier-model");
        settings.ModelCards[definition.ModelCardAlias!.ToLowerInvariant()] = card;

        // Act
        ModelProfile? resolved = resolver.ResolveByPreset(definition);

        // Assert
        Assert.AreSame(card, resolved, "Binding keys must not be case-sensitive.");
    }





    /// <summary>
    ///     A null preset is a programming defect, refused immediately.
    /// </summary>
    [TestMethod]
    public void ResolveByPreset_NullPreset_Throws()
    {
        // Arrange
        (_, ModelResolver resolver) = Resolver();

        // Act
        void Act() => resolver.ResolveByPreset(null!);

        // Assert
        Assert.ThrowsExactly<ArgumentNullException>(Act);
    }





    /// <summary>
    ///     The embedding card resolves when the platform has one.
    /// </summary>
    [TestMethod]
    public void ResolveEmbeddingCard_Configured_ReturnsCard()
    {
        // Arrange
        (SentinelCoreSettings settings, ModelResolver resolver) = Resolver();
        ModelProfile card = TestModelCards.OllamaCard("mxbai-embed-large:latest");
        settings.EmbeddingModel = card;

        // Act
        ModelProfile? resolved = resolver.ResolveEmbeddingCard();

        // Assert
        Assert.AreSame(card, resolved, "The single embedding card must resolve as configured.");
    }





    /// <summary>
    ///     Without an embedding card the resolver reports absence honestly: no card, no capability.
    /// </summary>
    [TestMethod]
    public void ResolveEmbeddingCard_Unconfigured_ReturnsNull()
    {
        // Arrange
        (SentinelCoreSettings _, ModelResolver resolver) = Resolver();

        // Act
        ModelProfile? resolved = resolver.ResolveEmbeddingCard();

        // Assert
        Assert.IsNull(resolved, "Absence of the embedding card must be reported so the platform degrades loudly.");
    }
}
