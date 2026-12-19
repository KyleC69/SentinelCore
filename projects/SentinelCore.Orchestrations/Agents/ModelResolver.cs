// Solution: SentinelCore
// Project:   SentinelCore.Orchestrations
// File:         ModelResolver.cs
// Author: Kyle L. Crowder
// Build Num:  121706



using Microsoft.Extensions.Options;

using SentinelCore.CaseFlowEngine.Infrastructure;
using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Agents.AgentPresets;




namespace SentinelCore.Orchestrations.Agents;





/// <summary>
///     Resolves the model card for an agent preset and the platform's single embedding card.
/// </summary>
public interface IModelResolver
{



    /// <summary>
    ///     Resolves the model card for a preset. The preset's own explicit profile wins; otherwise the card
    ///     is looked up in <see cref="SentinelCoreSettings.ModelCards" /> by the preset's
    ///     <see cref="AgentPresetDefinition.ModelCardAlias" />, bound by the canonical agent name when the
    ///     alias is unset. An unconfigured preset resolves <c>null</c> — a gate condition, never a hidden
    ///     fallback.
    /// </summary>
    /// <param name="preset">The preset whose card is resolved.</param>
    /// <returns>The bound card, or <c>null</c> when the preset has no card.</returns>
    ModelProfile? ResolveByPreset(AgentPresetDefinition preset);





    /// <summary>
    ///     Resolves the platform's single embedding card from
    ///     <see cref="SentinelCoreSettings.EmbeddingModel" />.
    /// </summary>
    /// <returns>The embedding card, or <c>null</c> when the platform has no embedding card.</returns>
    ModelProfile? ResolveEmbeddingCard();
}





/// <summary>
///     Default implementation of <see cref="IModelResolver" /> that reads from <see cref="SentinelCoreSettings" />.
/// </summary>
public sealed class ModelResolver : IModelResolver
{
    private readonly SentinelCoreSettings _options;








    public ModelResolver(IOptions<SentinelCoreSettings> options)
    {
        Throw.IfNull(options);
        _options = options.Value;
    }

    /// <summary>
    ///     Resolves the preset's card: the preset's own explicit profile wins; otherwise the card bound by
    ///     the preset's alias — its canonical name when the alias is unset — is looked up in the settings'
    ///     model cards. An unconfigured preset resolves <c>null</c>, the gate condition, never a fallback.
    /// </summary>
    /// <param name="preset">The preset whose card is resolved.</param>
    /// <returns>The bound card, or <c>null</c> when the preset has no card.</returns>
    public ModelProfile? ResolveByPreset(AgentPresetDefinition preset)
    {
        ArgumentNullException.ThrowIfNull(preset);

        if (preset.ModelProfile is not null)
        {
            return preset.ModelProfile;
        }

        string alias = preset.ModelCardAlias ?? preset.AgentName;

        return _options.ModelCards.TryGetValue(alias, out ModelProfile? card) ? card : null;
    }





    /// <summary>
    ///     Resolves the platform's single embedding card from the settings, or <c>null</c> when none is
    ///     configured.
    /// </summary>
    /// <returns>The embedding card, or <c>null</c> when the platform has no embedding card.</returns>
    public ModelProfile? ResolveEmbeddingCard()
    {
        return _options.EmbeddingModel;
    }
}
