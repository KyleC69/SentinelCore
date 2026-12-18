// Solution: SentinelCore
// Project:   SentinelCore.Tests
// File:         ModelConfigViewModelTests.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using SentinelCore.Contracts.Contracts;
using SentinelCore.UI.Models;
using SentinelCore.UI.Services;
using SentinelCore.UI.ViewModels;





namespace SentinelCore.Tests;





/// <summary>
///     Verifies the model configuration page's view model against the real store and a real settings
///     instance: one card per catalog binding alias, the single embedding card, and a save that persists
///     and applies in one motion.
/// </summary>
/// <remarks>
///     The view model is driven through its navigation lifecycle and its save method — the same paths the
///     page uses. Load is fire-and-forget by design, so the tests wait on the observable outcome (the
///     cards appearing) with a timeout instead of reaching into private state.
/// </remarks>
[TestClass]
public sealed class ModelConfigViewModelTests
{
    /// <summary>
    ///     The page must present one card per binding alias of the live catalog, plus the embedding card.
    /// </summary>
    [TestMethod]
    public async Task OnNavigatedTo_PopulatesCardPerCatalogAlias_AndEmbeddingCard()
    {
        // Arrange
        Context context = Create();
        try
        {
            context.Settings.ModelCards["TheCore"] = TestModelCards.OllamaCard("beam:cloud");

            // Act
            context.ViewModel.OnNavigatedTo(null);
            await WaitUntilAsync(() => context.ViewModel.Cards.Count > 0, "the preset cards to load").ConfigureAwait(false);

            // Assert
            IReadOnlyList<string> expectedKeys = TestModelCards.CatalogBindingKeys(context.Settings);
            Assert.AreEqual(expectedKeys.Count, context.ViewModel.Cards.Count, "Every catalog binding gets exactly one card, configured or not.");
            foreach (string key in expectedKeys)
            {
                Assert.IsNotNull(context.ViewModel.Cards.FirstOrDefault(card => string.Equals(card.AgentName, key, StringComparison.OrdinalIgnoreCase)), $"The catalog binding '{key}' must have a card.");
            }

            AgentModelCard coreCard = context.ViewModel.Cards.First(card => card.AgentName == "TheCore");
            Assert.AreEqual("beam:cloud", coreCard.ModelId, "A configured binding pre-populates its card.");
            Assert.AreEqual("TheCore", coreCard.Alias);
            Assert.IsTrue(coreCard.IsConfigured);

            AgentModelCard workerCard = context.ViewModel.Cards.First(card => card.AgentName == "GenericWorkerAgent");
            Assert.IsFalse(workerCard.IsConfigured, "An unconfigured binding presents an empty card — a decision still to be made.");
            Assert.AreEqual("Embedding", context.ViewModel.EmbeddingCard.AgentName, "The single embedding card is presented beside the preset cards.");
            Assert.IsFalse(context.ViewModel.EmbeddingCard.IsConfigured);
        }
        finally
        {
            Cleanup(context);
        }
    }





    /// <summary>
    ///     A save persists completed cards and the embedding card to the real file and applies them to the
    ///     live settings in the same motion.
    /// </summary>
    [TestMethod]
    public async Task SaveAsync_PersistsCardsAndEmbeddingModel_AppliesToLiveSettings()
    {
        // Arrange
        Context context = Create();
        try
        {
            context.ViewModel.OnNavigatedTo(null);
            await WaitUntilAsync(() => context.ViewModel.Cards.Count > 0, "the preset cards to load").ConfigureAwait(false);

            AgentModelCard coreCard = context.ViewModel.Cards.First(card => card.AgentName == "TheCore");
            coreCard.ModelId = "beam:cloud";
            coreCard.Endpoint = "http://127.0.0.1:11434";
            context.ViewModel.EmbeddingCard.ModelId = "mxbai-embed-large:latest";
            context.ViewModel.EmbeddingCard.Endpoint = "http://127.0.0.1:11434";

            // Act
            await context.ViewModel.SaveCommand.ExecuteAsync(null).ConfigureAwait(false);

            // Assert
            ModelConfigDocument? persisted = context.Store.Load();
            Assert.IsNotNull(persisted);
            Assert.IsTrue(persisted.ModelCards.ContainsKey("TheCore"), "A completed card must reach the document under its binding key.");
            Assert.AreEqual("beam:cloud", persisted.ModelCards["TheCore"].ModelId);
            Assert.IsNotNull(persisted.EmbeddingModel, "The embedding card must reach the document.");
            Assert.AreEqual("mxbai-embed-large:latest", persisted.EmbeddingModel.ModelId);

            Assert.IsNotNull(context.Settings.EmbeddingModel, "The save applies to the live settings too.");
            Assert.AreEqual("mxbai-embed-large:latest", context.Settings.EmbeddingModel.ModelId);
            Assert.AreEqual(1, context.Settings.ModelCards.Count, "Only a completed card is a decision to apply.");

            StringAssert.Contains(context.ViewModel.ResultMessage, "Saved. Unconfigured", "The remaining catalog cards were never completed, so the save must report them.");
            StringAssert.Contains(context.ViewModel.ResultMessage, "ManagerAgent", "The report names every binding that stayed gated.");
        }
        finally
        {
            Cleanup(context);
        }
    }





    /// <summary>
    ///     An incomplete card is reported by name and excluded: its preset stays gated rather than half
    ///     configured.
    /// </summary>
    [TestMethod]
    public async Task SaveAsync_IncompleteCard_ReportedAndExcluded()
    {
        // Arrange
        Context context = Create();
        try
        {
            context.ViewModel.OnNavigatedTo(null);
            await WaitUntilAsync(() => context.ViewModel.Cards.Count > 0, "the preset cards to load").ConfigureAwait(false);

            AgentModelCard coreCard = context.ViewModel.Cards.First(card => card.AgentName == "TheCore");
            coreCard.Endpoint = "http://127.0.0.1:11434";

            // Act — ModelId deliberately left empty: the card is incomplete by TheCore's own definition.
            await context.ViewModel.SaveCommand.ExecuteAsync(null).ConfigureAwait(false);

            // Assert
            StringAssert.Contains(context.ViewModel.ResultMessage, "TheCore", "The operator must be told exactly which bindings stayed gated.");

            ModelConfigDocument? persisted = context.Store.Load();
            Assert.IsNotNull(persisted);
            Assert.IsFalse(persisted.ModelCards.ContainsKey("TheCore"), "An incomplete card must not reach the document.");
            Assert.IsNull(persisted.EmbeddingModel, "No other card was completed, so the document carries none.");
        }
        finally
        {
            Cleanup(context);
        }
    }





    /// <summary>
    ///     After a finished load the save command is enabled again: the busy window re-opens execution.
    /// </summary>
    [TestMethod]
    public async Task SaveCommand_AfterLoadFinishes_IsEnabled()
    {
        // Arrange
        Context context = Create();
        try
        {
            context.ViewModel.OnNavigatedTo(null);

            // Act
            await WaitUntilAsync(() => context.ViewModel.Cards.Count > 0, "the load to finish").ConfigureAwait(false);

            // Assert
            Assert.IsTrue(context.ViewModel.SaveCommand.CanExecute(null), "A finished load re-enables the save command.");
        }
        finally
        {
            Cleanup(context);
        }
    }





    private sealed record Context(ModelConfigViewModel ViewModel, SentinelCoreSettings Settings, FileModelConfigStore Store, string Path);





    private static Context Create()
    {
        string path = Path.Combine(Path.GetTempPath(), "SentinelCoreTests", Guid.NewGuid().ToString("N") + ".json");
        FileModelConfigStore store = new(NullLogger<FileModelConfigStore>.Instance, path);
        SentinelCoreSettings settings = new();
        ModelConfigViewModel viewModel = new(store, Options.Create(settings), NullLogger<ModelConfigViewModel>.Instance);
        return new(viewModel, settings, store, path);
    }





    private static async Task WaitUntilAsync(Func<bool> condition, string what, int timeoutMilliseconds = 5000)
    {
        DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMilliseconds);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                Assert.Fail($"Timed out waiting for {what}.");
            }

            await Task.Delay(25).ConfigureAwait(false);
        }
    }





    private static void Cleanup(Context context)
    {
        try
        {
            if (File.Exists(context.Path))
            {
                File.Delete(context.Path);
            }
        }
        catch (IOException)
        {
        }
    }
}
