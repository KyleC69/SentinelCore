// Solution: SentinelCore
// Project:   SentinelCore.UI
// File:         ModelConfigViewModel.cs
// Author: Kyle L. Crowder
// Build Num:  121707



using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SentinelCore.Contracts.Contracts;
using SentinelCore.Orchestrations.Agents;
using SentinelCore.Orchestrations.Agents.AgentPresets;
using SentinelCore.UI.Models;
using SentinelCore.UI.Services;




namespace SentinelCore.UI.ViewModels;





/// <summary>
///     View-model for the Model Configuration page. Owns one configuration card per preset binding
///     alias (provider, model, endpoint, tuning) plus the platform's single embedding card. Saving
///     persists the document and applies it to the live <see cref="SentinelCoreSettings" /> so the next
///     agent build uses the new values. Presets without a card are gated at the factory — there is no
///     fallback.
/// </summary>
public sealed partial class ModelConfigViewModel : ObservableObject, INavigationAware
{

    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private ObservableCollection<AgentModelCard> _cards = [];

    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _isBusy;

    private readonly ILogger<ModelConfigViewModel> _logger;

    private AgentModelCard _embeddingCard = new("Embedding", null);

    /// <summary>
    ///     The platform's single embedding card. It serves every vector consumer and warrants the platform
    ///     dimension, which the page shows read-only so a model outside the dimension is obvious before it
    ///     is chosen.
    /// </summary>
    public AgentModelCard EmbeddingCard
    {
        get => _embeddingCard;
        set
        {
            if (SetProperty(ref _embeddingCard, value))
            {
                SaveCommand.NotifyCanExecuteChanged();
            }
        }
    }

    /// <summary>
    ///     The binding aliases the preset catalog binds through — the valid keys a card can carry.
    /// </summary>
    public IReadOnlyList<string> AvailableAliases { get; } = CatalogAliases();

    [ObservableProperty] private bool _showResult;

    private readonly IModelConfigStore _store;

    [ObservableProperty] private string _resultMessage = string.Empty;

    private readonly SentinelCoreSettings _settings;








    /// <summary>
    ///     Creates the view-model and loads a card for every catalog agent.
    /// </summary>
    /// <param name="store">The persistence store for the configuration document.</param>
    /// <param name="settingsOptions">The live SentinelCore settings.</param>
    /// <param name="logger">The logger for this view-model.</param>
    public ModelConfigViewModel(IModelConfigStore store, IOptions<SentinelCoreSettings> settingsOptions, ILogger<ModelConfigViewModel> logger)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _settings = (settingsOptions ?? throw new ArgumentNullException(nameof(settingsOptions))).Value;
    }








    /// <summary>
    ///     Gets the supported model providers for the provider combo boxes.
    /// </summary>
    public IReadOnlyList<ModelProfile.ModelProvider> Providers { get; } = Enum.GetValues<ModelProfile.ModelProvider>().ToList();








    public void OnNavigatedFrom()
    {
    }








    public void OnNavigatedTo(object? parameter)
    {
        _ = LoadAsync();
    }








    private bool CanSave() => !IsBusy && Cards.Count > 0;








    /// <summary>
    ///     Loads a card for every catalog agent, pre-populated from the live settings.
    /// </summary>
    private async Task LoadAsync()
    {
        IsBusy = true;

        try
        {
            List<AgentModelCard> cards = new();
            foreach (string alias in AvailableAliases)
            {
                _settings.ModelCards.TryGetValue(alias, out ModelProfile? profile);
                cards.Add(new(alias, profile));
            }

            EmbeddingCard = new("Embedding", _settings.EmbeddingModel);
            Cards = new(cards);
            _logger.LogTrace("Loaded {Count} agent model cards.", cards.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load agent model cards.");
            ResultMessage = $"Error loading configuration: {ex.Message}";
            ShowResult = true;
        }
        finally
        {
            IsBusy = false;
        }
    }








    /// <summary>
    ///     Persists every complete card to the store and applies them to the live
    ///     settings so the next agent build uses the new values. Incomplete cards
    ///     are reported — those agents remain gated.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        IsBusy = true;
        ShowResult = false;

        try
        {
            ModelConfigDocument document = new();

            List<string> incomplete = new();
            foreach (AgentModelCard card in Cards)
            {
                ModelProfile? profile = card.ToModelProfile();

                if (profile is null)
                {
                    if (!ReferenceEquals(card.AgentName, null))
                    {
                        incomplete.Add(card.AgentName);
                    }

                    continue;
                }

                document.ModelCards[BindingKey(card)] = profile;
            }

            document.EmbeddingModel = EmbeddingCard.ToModelProfile();

            _store.Save(document);

            // Apply to the live settings — agents are rebuilt per orchestration,
            // so the next run picks these up.
            ApplyCards(document.ModelCards, document.EmbeddingModel);

            if (incomplete.Count > 0)
            {
                ResultMessage = $"Saved. Unconfigured (features using these agents stay gated): {string.Join(", ", incomplete)}";
            }
            else
            {
                ResultMessage = "All agent models saved.";
            }

            ShowResult = true;
            _logger.LogInformation("Saved model configuration for {Count} cards ({Incomplete} incomplete).", document.ModelCards.Count, incomplete.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save model configuration.");
            ResultMessage = $"Error saving configuration: {ex.Message}";
            ShowResult = true;
        }
        finally
        {
            IsBusy = false;

            // Keep the result visible for at least 3 seconds so the user can read it.
            _ = Task.Delay(3000).ContinueWith(_ => ShowResult = false);
        }
    }





    /// <summary>
    ///     The document key a card is saved under: its binding alias, or the canonical name when the alias
    ///     was left unset. A preset without a matching key stays gated, which is the intended outcome.
    /// </summary>
    /// <param name="card">The card being saved.</param>
    /// <returns>The binding key: the alias when set, otherwise the card's name; empty when the card carries neither.</returns>
    private static string BindingKey(AgentModelCard card)
    {
        return string.IsNullOrWhiteSpace(card.Alias) ? card.AgentName ?? string.Empty : card.Alias;
    }





    /// <summary>
    ///     Applies saved cards and the embedding card to the live settings.
    /// </summary>
    /// <param name="cards">The saved cards keyed by binding alias.</param>
    /// <param name="embeddingModel">The saved embedding card, or <c>null</c> when unconfigured.</param>
    private void ApplyCards(IDictionary<string, ModelProfile> cards, ModelProfile? embeddingModel)
    {
        _settings.ModelCards.Clear();

        foreach (KeyValuePair<string, ModelProfile> entry in cards)
        {
            ModelProfile profile = entry.Value;
            profile.Alias = string.IsNullOrWhiteSpace(profile.Alias) ? entry.Key : profile.Alias;
            _settings.ModelCards[entry.Key] = profile;
        }

        _settings.EmbeddingModel = embeddingModel;
    }





    /// <summary>
    ///     Reads the binding aliases the preset catalog binds through, in catalog order.
    /// </summary>
    /// <returns>The distinct binding aliases of the preset catalog.</returns>
    private static List<string> CatalogAliases()
    {
        List<string> aliases = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        foreach (AgentPreset preset in Enum.GetValues<AgentPreset>())
        {
            AgentPresetDefinition definition = AgentPresetDefinition.FromName(preset);
            string alias = definition.ModelCardAlias ?? definition.AgentName;

            if (seen.Add(alias))
            {
                aliases.Add(alias);
            }
        }

        return aliases;
    }
}
