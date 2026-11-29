using System.Collections.ObjectModel;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Json;
using Attribute = GameLibrary.Models.Attributes.Attribute;

namespace GameMaker.UX.ViewModels.ElementsPage;

/// <summary>
/// The Elements page: a card saying which artes deal the element and who is weak to it or resists it, over every
/// actor's and enemy's rate for it, edited in one place instead of on each fighter's page.
/// </summary>
public partial class ElementsPageViewModel(IGameDataService gameDataService, IJsonService jsonService) : BaseViewModel<Attribute>(jsonService)
{
    #region Fields

    private Attribute? _watched;

    #endregion

    #region Properties

    public IGameDataService GameDataService => gameDataService;

    protected override ObservableCollection<Attribute> EntityCollection => gameDataService.Elements;

    public IReadOnlyList<ElementRateRow> Rates
    {
        get;
        private set => SetField(ref field, value);
    } = [];

    public string Summary
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    public IReadOnlyList<string> Problems
    {
        get;
        private set => SetField(ref field, value);
    } = [];

    public bool HasProblems
    {
        get;
        private set => SetField(ref field, value);
    }

    public string UsedBy
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    #endregion

    #region Actions

    protected override Task OnSelectedIndexChanged(int index)
    {
        if (_watched is not null) _watched.PropertyChanged -= OnElementChanged;
        _watched = SelectedEntity;
        if (_watched is not null) _watched.PropertyChanged += OnElementChanged;

        RefreshRates();
        RefreshInsights();
        return Task.CompletedTask;
    }

    // fighters, artes, equipment and states may have changed on their own pages since this one was last shown
    protected override Task LoadedAction()
    {
        RefreshRates();
        RefreshInsights();
        return Task.CompletedTask;
    }

    #endregion

    #region Private methods

    private void OnElementChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => RefreshInsights();

    private void RefreshRates()
    {
        Rates = SelectedEntity is { } element
            ? ElementInsights.Rated(gameDataService).Select(x => new ElementRateRow(x.fighter, element.Guid, x.kind, RefreshInsights)).ToArray()
            : [];
    }

    private void RefreshInsights()
    {
        if (SelectedEntity is not { } element)
        {
            Summary = string.Empty;
            Problems = [];
            HasProblems = false;
            UsedBy = string.Empty;
            return;
        }

        Summary = ElementInsights.Describe(element, gameDataService);
        Problems = ElementInsights.Problems(element, gameDataService);
        HasProblems = Problems.Count > 0;
        UsedBy = ElementInsights.UsedBy(element, gameDataService);
    }

    #endregion
}
