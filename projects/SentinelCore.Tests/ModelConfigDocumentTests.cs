// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         ModelConfigDocumentTests.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using SentinelCore.Contracts.Contracts;
using SentinelCore.UI.Services;





namespace SentinelCore.Tests;





/// <summary>
///     Verifies the persisted model-configuration document: the wire shape, the round-trip, and the
///     zero-legacy posture.
/// </summary>
/// <remarks>
///     The document is the persisted authority for model selection, so its wire names and its round-trip
///     are contracts, pinned here. A document in the pre-card shape is obsolete by decision (nothing in
///     the platform is released; there are no compatibility surfaces), and the tests prove the honest
///     consequence rather than pretending a translation exists.
/// </remarks>
[TestClass]
public sealed class ModelConfigDocumentTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), "SentinelCoreTests", Guid.NewGuid().ToString("N") + ".json");





    private static ModelProfile Card(string alias, string modelId, float temperature = 0.5f)
    {
        return new(endpoint: "http://127.0.0.1:11434", modelId: modelId, temperature: temperature, maxOutputTokens: 25000, topK: 20, topP: 0.15f, provider: ModelProfile.ModelProvider.Ollama, alias: alias);
    }





    /// <summary>
    ///     Saving through the real store and loading back must preserve cards and the embedding card.
    /// </summary>
    [TestMethod]
    public void DocumentRoundTrip_KeepsCardsAndEmbeddingCard()
    {
        // Arrange
        string path = TempPath();
        try
        {
            FileModelConfigStore store = new(Microsoft.Extensions.Logging.Abstractions.NullLogger<FileModelConfigStore>.Instance, path);
            ModelConfigDocument document = new()
            {
                    ModelCards =
                    {
                            ["TheCore"] = Card("TheCore", "beam:cloud", 0.85f),
                            ["ManagerAgent"] = Card("ManagerAgent", "beam:cloud", 0.85f)
                    },
                    EmbeddingModel = TestModelCards.OllamaCard("mxbai-embed-large:latest")
            };

            // Act
            store.Save(document);
            ModelConfigDocument? loaded = store.Load();

            // Assert
            Assert.IsNotNull(loaded);
            Assert.AreEqual(2, loaded.ModelCards.Count, "Both cards must survive the round-trip.");
            Assert.AreEqual("beam:cloud", loaded.ModelCards["TheCore"].ModelId, "The binding key must survive the round-trip exactly as saved — the file is the authority.");
            Assert.AreEqual(0.85f, loaded.ModelCards["TheCore"].Temperature, 0.0001f, "Tuning is the point of granular cards.");
            Assert.AreEqual(25000, loaded.ModelCards["TheCore"].MaxOutputTokens);
            Assert.AreEqual(20, loaded.ModelCards["TheCore"].TopK);
            Assert.AreEqual(0.15f, loaded.ModelCards["TheCore"].TopP, 0.0001f);
            Assert.AreEqual("TheCore", loaded.ModelCards["TheCore"].Alias, "The card's own alias must survive with it.");
            Assert.IsNotNull(loaded.EmbeddingModel, "The embedding card must survive the round-trip.");
            Assert.AreEqual("mxbai-embed-large:latest", loaded.EmbeddingModel.ModelId);
        }
        finally
        {
            TryDelete(path);
        }
    }





    /// <summary>
    ///     The persisted wire keys are the contract: modelCards and embeddingModel, and no tier shape.
    /// </summary>
    [TestMethod]
    public void SavedDocument_UsesTheCardWireNames()
    {
        // Arrange
        string path = TempPath();
        try
        {
            FileModelConfigStore store = new(Microsoft.Extensions.Logging.Abstractions.NullLogger<FileModelConfigStore>.Instance, path);
            ModelConfigDocument document = new()
            {
                    ModelCards = { ["TheCore"] = Card("TheCore", "beam:cloud") },
                    EmbeddingModel = TestModelCards.OllamaCard("mxbai-embed-large:latest")
            };

            // Act
            store.Save(document);
            string json = File.ReadAllText(path);

            // Assert
            StringAssert.Contains(json, "\"modelCards\"", "The card section's wire name is a contract.");
            StringAssert.Contains(json, "\"embeddingModel\"", "The embedding section's wire name is a contract.");
            Assert.IsFalse(json.Contains("tierModels", StringComparison.OrdinalIgnoreCase), "The old tier shape must not be written.");
        }
        finally
        {
            TryDelete(path);
        }
    }





    /// <summary>
    ///     A pre-card document is obsolete, not translated: it honestly reads as no cards.
    /// </summary>
    [TestMethod]
    public void OldShapeDocument_LoadsAsNoCardsAndNoEmbeddingCard()
    {
        // Arrange
        string path = TempPath();
        const string LegacyJson =
                """
                {
                  "tierModels": {
                    "Core": { "Alias": "Core", "Endpoint": "http://127.0.0.1:11434", "ModelId": "beam:cloud", "Provider": 0, "Temperature": 0.85, "TopK": 40, "TopP": 0.55, "MaxOutputTokens": 25000, "ApiKey": null, "ExecutionProvider": null, "ModelPath": null },
                    "Embedding": { "Alias": "Embed", "Endpoint": "http://127.0.0.1:11434", "ModelId": "mxbai-embed-large:latest", "Provider": 0 }
                  }
                }
                """;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, LegacyJson);
            FileModelConfigStore store = new(Microsoft.Extensions.Logging.Abstractions.NullLogger<FileModelConfigStore>.Instance, path);

            // Act
            ModelConfigDocument? loaded = store.Load();

            // Assert
            Assert.IsNotNull(loaded, "The old shape must not be treated as corrupt — it is simply obsolete.");
            Assert.AreEqual(0, loaded.ModelCards.Count, "Cards are decisions: an old document supplies none, and the operator configures anew.");
            Assert.IsNull(loaded.EmbeddingModel, "The embedding card must come from the embeddingModel key, which the old shape does not carry.");
        }
        finally
        {
            TryDelete(path);
        }
    }





    /// <summary>
    ///     A nonexistent document file reads as absent, not as an empty catalog.
    /// </summary>
    [TestMethod]
    public void Load_MissingFile_ReturnsNull()
    {
        // Arrange
        FileModelConfigStore store = new(Microsoft.Extensions.Logging.Abstractions.NullLogger<FileModelConfigStore>.Instance, TempPath());

        // Act
        ModelConfigDocument? loaded = store.Load();

        // Assert
        Assert.IsNull(loaded, "A missing file is an empty slate, not a valid empty catalog.");
    }





    private static Microsoft.Extensions.Logging.Abstractions.NullLogger<T> NullLogger<T>() where T : class => Microsoft.Extensions.Logging.Abstractions.NullLogger<T>.Instance;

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
            // A temp file that cannot be deleted must not fail a green contract test.
        }
    }
}
