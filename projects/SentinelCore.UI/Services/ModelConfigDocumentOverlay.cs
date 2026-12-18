// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         ModelConfigDocumentOverlay.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using Microsoft.Extensions.Options;

using SentinelCore.Contracts.Contracts;



namespace SentinelCore.UI.Services;



/// <summary>
///     Overlays the persisted <see cref="ModelConfigDocument" /> onto the live
///     <see cref="SentinelCoreSettings" /> when the options are first resolved.
/// </summary>
/// <remarks>
///     A saved card wins; nothing is seeded and nothing falls back. Each card is registered under its
///     binding alias as the key, and the profiles own alias is set to the key so the document and the
///     settings stay in step. Nothing is released by the platform, so there is no migration or legacy
///     tolerance: a document in an older shape is obsolete and the operator edits the cards anew.
/// </summary>
public sealed class ModelConfigDocumentOverlay(IModelConfigStore store) : IConfigureOptions<SentinelCoreSettings>
{
    private readonly IModelConfigStore _store = store ?? throw new ArgumentNullException(nameof(store));






    public void Configure(SentinelCoreSettings options)
    {
        ArgumentNullException.ThrowIfNull(options);

        ModelConfigDocument? document = _store.Load();

        if (document is null)
        {
            return;
        }

        // The document is the persisted authority: whatever it carries — an empty catalog included — is
        // what the live settings carry. Nothing is seeded, and nothing survives that the document lacks.
        ApplyCards(options, document.ModelCards);

        options.EmbeddingModel = document.EmbeddingModel;
    }






    /// <summary>
    ///     Registers every card under the binding alias as its key.
    /// </summary>
    /// <param name="options">The live settings the cards are applied to.</param>
    /// <param name="cards">The cards keyed by binding alias.</param>
    /// <remarks>
    ///     The profile's own alias is synchronized to the binding key unconditionally: the key is the
    ///     identity, and a profile whose alias disagreed with the key it was found under would make the
    ///     document and the settings disagree about which card a preset gets.
    /// </remarks>
    private static void ApplyCards(SentinelCoreSettings options, IDictionary<string, ModelProfile> cards)
    {
        options.ModelCards.Clear();

        foreach (KeyValuePair<string, ModelProfile> entry in cards)
        {
            ModelProfile profile = entry.Value;
            profile.Alias = entry.Key;
            options.ModelCards[entry.Key] = profile;
        }
    }





}
