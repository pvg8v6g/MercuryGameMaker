using System.Collections.ObjectModel;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Json;
using Attribute = GameLibrary.Models.Attributes.Attribute;

namespace GameMaker.UX.ViewModels.AttributesPage;

/// <summary>
/// The Attributes page: a card saying what job the battle gives the attribute and who grows it, over the list of the
/// battle's jobs (the attribute names it reads), so a renamed or missing one shows before the battle quietly reads 0.
/// </summary>
public partial class AttributesPageViewModel(IGameDataService gameDataService, IJsonService jsonService) : BaseViewModel<Attribute>(jsonService)
{
    #region Fields

    private Attribute? _watched;

    private bool _watchingList;

    #endregion

    #region Properties

    public IGameDataService GameDataService => gameDataService;

    protected override ObservableCollection<Attribute> EntityCollection => gameDataService.Attributes;

    public IReadOnlyList<BattleRoleRow> Roles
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
        if (_watched is not null) _watched.PropertyChanged -= OnAttributeChanged;
        _watched = SelectedEntity;
        if (_watched is not null) _watched.PropertyChanged += OnAttributeChanged;

        Refresh();
        return Task.CompletedTask;
    }

    // disciplines, equipment and states may have changed on their own pages since this one was last shown
    protected override Task LoadedAction()
    {
        if (!_watchingList)
        {
            // a new or deleted attribute can fill or empty one of the battle's jobs
            gameDataService.Attributes.CollectionChanged += (_, _) => Refresh();
            _watchingList = true;
        }

        Refresh();
        return Task.CompletedTask;
    }

    #endregion

    #region Private methods

    private void OnAttributeChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        Roles = AttributeInsights.Rows(SelectedEntity, gameDataService);

        if (SelectedEntity is not { } attribute)
        {
            Summary = string.Empty;
            Problems = [];
            HasProblems = false;
            UsedBy = string.Empty;
            return;
        }

        Summary = AttributeInsights.Describe(attribute, gameDataService);
        Problems = AttributeInsights.Problems(attribute, gameDataService);
        HasProblems = Problems.Count > 0;
        UsedBy = AttributeInsights.UsedBy(attribute, gameDataService);
    }

    #endregion
}
