// Solution: SentinelCore
// Project: SentinelCore.UI
// File:         ModelConfigDocumentOverlay.cs
// Author: Kyle L. Crowder
// Build Num:  121510



using Microsoft.Extensions.Options;

using SentinelCore.Contracts.Contracts;

using System.Collections.Generic;



namespace SentinelCore.UI.Services;





/// <summary>
///     Overlays the persisted <see cref="ModelConfigDocument" /> onto the live
///     <see cref="SentinelCoreSettings" /> when the options are first resolved.
///     Registered after the tier-default seeding, so a saved profile wins.
/// </summary>
public sealed class ModelConfigDocumentOverlay(IModelConfigStore store) : IConfigureOptions<SentinelCoreSettings>
{
    private readonly IModelConfigStore _store = store ?? throw new ArgumentNullException(nameof(store));



    public void Configure(SentinelCoreSettings options)
    {
        ArgumentNullException.ThrowIfNull(options);

        ModelConfigDocument? document = _store.Load();

        if (document is not null)
        {
            foreach (KeyValuePair<ModelTier, ModelProfile> entry in document.TierModels)
            {
                options.TierModels[entry.Key] = entry.Value;
            }
        }
    }
}
