using System.Collections.ObjectModel;
using GameLibrary.Models.Items;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Json;
using GameMaker.UX.ViewModels.Fields;
using GameMaker.UX.ViewModels.ItemsPage;

namespace GameMaker.UX.ViewModels.EquipmentPage;

/// <summary>
/// The Equipment page. A piece is shown as a card saying what it does while it's worn in plain words (with anything
/// that would stop it working, and who drops or starts with it), over its Equipment group and what it adds, added and
/// removed like blocks. The groups are built from <see cref="EquipmentFields"/>.
/// </summary>
public class EquipmentPageViewModel(IGameDataService gameDataService, IJsonService jsonService) : BaseViewModel<Equipment>(jsonService)
{
    #region Properties

    public IGameDataService GameDataService => gameDataService;

    public FieldGroups<Equipment> Effects { get; } = EquipmentFields.Effects(gameDataService);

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

    protected override ObservableCollection<Equipment> EntityCollection => gameDataService.Equipment;

    #endregion

    #region Actions

    protected override Task OnSelectedIndexChanged(int index)
    {
        if (!_watchingGroups)
        {
            Effects.Changed += RefreshInsights;
            _watchingGroups = true;
        }

        Effects.Bind(SelectedEntity);
        RefreshInsights();
        RefreshUsedBy();
        return Task.CompletedTask;
    }

    // other pages may have started or stopped dropping or equipping it since it was last shown
    protected override Task LoadedAction()
    {
        RefreshInsights();
        RefreshUsedBy();
        return Task.CompletedTask;
    }

    #endregion

    #region Private methods

    private void RefreshInsights()
    {
        if (SelectedEntity is not { } equipment)
        {
            Summary = string.Empty;
            Problems = [];
            HasProblems = false;
            return;
        }

        Summary = EquipmentInsights.Describe(equipment, gameDataService);
        Problems = EquipmentInsights.Problems(equipment, gameDataService);
        HasProblems = Problems.Count > 0;
    }

    private void RefreshUsedBy()
    {
        UsedBy = SelectedEntity is { } equipment ? ItemInsights.UsedBy(equipment, gameDataService) : string.Empty;
    }

    #endregion

    #region Fields

    private bool _watchingGroups;

    #endregion
}
