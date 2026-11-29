using System.Collections.ObjectModel;
using GameLibrary.Models.States;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Json;
using GameMaker.UX.ViewModels.Fields;

namespace GameMaker.UX.ViewModels.StatesPage;

/// <summary>
/// The States page. A state is shown as a card saying what it does in plain words (with anything that would stop it
/// working as meant, and who uses it), over its State group and the effects it's built from, added and removed like
/// blocks. Everything is built from <see cref="StateFields"/>; a new state offers templates to start from.
/// </summary>
public class StatesPageViewModel(IGameDataService gameDataService, IJsonService jsonService) : BaseViewModel<State>(jsonService)
{
    #region Properties

    public IGameDataService GameDataService => gameDataService;

    public FieldGroups<State> Effects { get; } = StateFields.Effects(gameDataService);

    public TemplateItem[] Templates => field ??= [.. StateTemplates.All.Select(x => new TemplateItem(x.Name, x.Description, x.Glyph, () => ApplyTemplate(x)))];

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

    protected override ObservableCollection<State> EntityCollection => gameDataService.States;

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

    // other pages may have started or stopped using this state since it was last shown
    protected override Task LoadedAction()
    {
        RefreshInsights();
        RefreshUsedBy();
        return Task.CompletedTask;
    }

    // sets the picked state up as the template's kind. Its name and icon stay
    private Task ApplyTemplate(StateTemplate template)
    {
        if (SelectedEntity is not { } state) return Task.CompletedTask;

        Effects.ResetAll(state);
        StateTemplates.ClearBasics(state);
        template.Apply(state);
        foreach (var key in template.Opens) Effects.Open(state, key);
        Effects.Refresh();
        return Task.CompletedTask;
    }

    #endregion

    #region Private methods

    private void RefreshInsights()
    {
        if (SelectedEntity is not { } state)
        {
            Summary = string.Empty;
            Problems = [];
            HasProblems = false;
            return;
        }

        Summary = StateInsights.Describe(state, gameDataService);
        Problems = StateInsights.Problems(state, gameDataService);
        HasProblems = Problems.Count > 0;
    }

    // who uses it only changes on other pages, so it's read when the state is picked or the page is shown
    private void RefreshUsedBy()
    {
        UsedBy = SelectedEntity is { } state ? StateInsights.UsedBy(state, gameDataService) : string.Empty;
    }

    #endregion

    #region Fields

    private bool _watchingGroups;

    #endregion
}
