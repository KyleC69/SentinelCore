// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         ModelConfigDocumentOverlayTests.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using Microsoft.Extensions.Logging.Abstractions;

using SentinelCore.Contracts.Contracts;
using SentinelCore.UI.Services;





namespace SentinelCore.Tests;





/// <summary>
///     Verifies the overlay: a saved card wins, is registered under its binding alias, and a missing or
///     obsolete document leaves the settings honest.
/// </summary>
/// <remarks>
///     The overlay runs against the real <see cref="FileModelConfigStore" /> pointed at a real temp file —
///     the same persistence path the application uses. No settings are seeded by the platform itself, so
///     what the overlay applies is exactly what the document carries.
/// </remarks>
[TestClass]
public sealed class ModelConfigDocumentOverlayTests
{
    /// <summary>
    ///     A saved card must land on the live settings under its binding alias, with the profile's own
    ///     alias synchronized to the key.
    /// </summary>
    [TestMethod]
    public void Configure_SavedCards_AppliedUnderBindingAliases()
    {
        // Arrange
        string path = TempPath();
        try
        {
            FileModelConfigStore store = new(NullLogger<FileModelConfigStore>.Instance, path);
            ModelConfigDocument document = new()
            {
                    ModelCards =
                    {
                            ["TheCore"] = TestModelCards.OllamaCard("beam:cloud"),
                            ["UtilityAgent"] = TestModelCards.OllamaCard("utility-model")
                    }
            };
            store.Save(document);
            SentinelCoreSettings settings = new();
            ModelConfigDocumentOverlay overlay = new(store);

            // Act
            overlay.Configure(settings);

            // Assert
            Assert.AreEqual(2, settings.ModelCards.Count, "Every saved card is a decision the live settings must carry.");
            Assert.AreEqual("beam:cloud", settings.ModelCards["TheCore"].ModelId);
            Assert.AreEqual("TheCore", settings.ModelCards["TheCore"].Alias, "The profile's alias is synchronized to its binding key so the document and the settings stay in step.");
            Assert.AreEqual("utility-model", settings.ModelCards["utilityagent"].ModelId, "Binding keys must resolve case-insensitively end to end.");
        }
        finally
        {
            TryDelete(path);
        }
    }





    /// <summary>
    ///     The embedding card applies to the settings as the single vector authority.
    /// </summary>
    [TestMethod]
    public void Configure_EmbeddingCard_Applied()
    {
        // Arrange
        string path = TempPath();
        try
        {
            FileModelConfigStore store = new(NullLogger<FileModelConfigStore>.Instance, path);
            ModelProfile embeddingCard = TestModelCards.OllamaCard("mxbai-embed-large:latest");
            store.Save(new ModelConfigDocument { EmbeddingModel = embeddingCard });
            SentinelCoreSettings settings = new();
            ModelConfigDocumentOverlay overlay = new(store);

            // Act
            overlay.Configure(settings);

            // Assert
            Assert.IsNotNull(settings.EmbeddingModel, "The embedding card must reach the live settings.");
            Assert.AreEqual("mxbai-embed-large:latest", settings.EmbeddingModel.ModelId);
        }
        finally
        {
            TryDelete(path);
        }
    }





    /// <summary>
    ///     A missing document must not disturb the settings — the overlay applies only what was persisted.
    /// </summary>
    [TestMethod]
    public void Configure_MissingDocument_LeavesSettingsUnchanged()
    {
        // Arrange
        FileModelConfigStore store = new(NullLogger<FileModelConfigStore>.Instance, TempPath());
        SentinelCoreSettings settings = new();
        settings.ModelCards["Marker"] = TestModelCards.OllamaCard("marker-model");
        ModelConfigDocumentOverlay overlay = new(store);

        // Act
        overlay.Configure(settings);

        // Assert
        Assert.AreEqual(1, settings.ModelCards.Count, "An absent document must not clear or alter existing decisions.");
        Assert.IsNull(settings.EmbeddingModel);
    }





    /// <summary>
    ///     An empty saved document is a real catalog decision: it removes the cards.
    /// </summary>
    [TestMethod]
    public void Configure_EmptyDocument_ClearsTheCards()
    {
        // Arrange
        string path = TempPath();
        try
        {
            FileModelConfigStore store = new(NullLogger<FileModelConfigStore>.Instance, path);
            store.Save(new ModelConfigDocument());
            SentinelCoreSettings settings = new();
            settings.ModelCards["Stale"] = TestModelCards.OllamaCard("stale-model");
            ModelConfigDocumentOverlay overlay = new(store);

            // Act
            overlay.Configure(settings);

            // Assert
            Assert.AreEqual(0, settings.ModelCards.Count, "The document is the authority: an operator who saved an empty catalog decided for an empty catalog.");
            Assert.IsNull(settings.EmbeddingModel);
        }
        finally
        {
            TryDelete(path);
        }
    }





    private static string TempPath() => Path.Combine(Path.GetTempPath(), "SentinelCoreTests", Guid.NewGuid().ToString("N") + ".json");





    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
    }
}
