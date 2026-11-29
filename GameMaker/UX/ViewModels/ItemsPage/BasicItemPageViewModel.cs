using GameLibrary.Enumerations;
using GameLibrary.Models.Items;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Json;
using GameMaker.UX.ViewModels.Fields;

namespace GameMaker.UX.ViewModels.ItemsPage;

/// <summary>
/// A page for items that only have the basics for now (ingredients, materials): a card saying what the item is in plain
/// words (and who drops it), over its fixed group (price, menu category). When cooking or crafting gives them more to
/// set, it goes in <see cref="Groups"/> as effects and shows on both pages without touching their XAML.
/// </summary>
public abstract class BasicItemPageViewModel<T>(IGameDataService gameDataService, IJsonService jsonService) : BaseViewModel<T>(jsonService)
    where T : Item, new()
{
    #region Properties

    public IGameDataService GameDataService => gameDataService;

    public FieldGroups<T> Effects => field ??= Groups();

    // "An ingredient for cooking", for the summary
    protected abstract string Kind { get; }

    // the glyph and title of the fixed group
    protected abstract (string title, string glyph) Basics { get; }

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

    // other pages may have started or stopped dropping it since it was last shown
    protected override Task LoadedAction()
    {
        RefreshInsights();
        RefreshUsedBy();
        return Task.CompletedTask;
    }

    #endregion

    #region Private methods

    // the fixed group; a page with more to set adds its effects after it
    protected virtual FieldGroups<T> Groups() => new(BasicsGroup());

    protected FieldGroup<T> BasicsGroup()
    {
        var (title, glyph) = Basics;
        return new FieldGroup<T>("basics", title, "What it costs and where it shows in the item menus.", glyph)
            .Whole("Price", "What it costs in a shop.", x => x.Cost, (x, v) => x.Cost = v, min: 0)
            .Choice("Menu Category", "Which tab of the item menus it shows under.", x => x.Sort, (x, v) => x.Sort = v, ItemFields.Sorts);
    }

    private void RefreshInsights()
    {
        if (SelectedEntity is not { } item)
        {
            Summary = string.Empty;
            Problems = [];
            HasProblems = false;
            return;
        }

        var category = ItemFields.Sorts.First(x => x.Item1 == item.Sort).Item2;
        var shows = item.Sort == ItemSort.All ? "It only shows under All in the item menus." : $"Shows under {category} in the item menus.";
        Summary = $"{Kind}. {shows} {(item.Cost > 0 ? $"Costs {item.Cost}." : "Can't be bought.")}";
        Problems = item.Sort == ItemSort.All ? ["Its menu category is Unsorted, so it only shows under All in the item menus. Pick a category."] : [];
        HasProblems = Problems.Count > 0;
    }

    private void RefreshUsedBy()
    {
        UsedBy = SelectedEntity is { } item ? ItemInsights.UsedBy(item, gameDataService) : string.Empty;
    }

    #endregion

    #region Fields

    private bool _watchingGroups;

    #endregion
}
