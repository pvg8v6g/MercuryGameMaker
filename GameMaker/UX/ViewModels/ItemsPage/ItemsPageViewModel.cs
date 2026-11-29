using System.Collections.ObjectModel;
using System.Collections.Specialized;
using GameLibrary.Models.Areas;
using GameLibrary.Models.Items;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Json;
using GameMaker.UX.Components.GridArea;
using GameMaker.UX.ViewModels.Fields;

namespace GameMaker.UX.ViewModels.ItemsPage;

/// <summary>
/// The Items page (consumables). An item is shown as a card saying what it does in plain words (with anything that
/// would stop it working, and who drops it), over its Item group and the effects it's built from, added and removed
/// like blocks, then where it lands and what plays. The groups are built from <see cref="ItemFields"/>; a new item
/// offers templates to start from.
/// </summary>
public class ItemsPageViewModel(IGameDataService gameDataService, IJsonService jsonService) : BaseViewModel<Consumable>(jsonService)
{
    #region Properties

    public IGameDataService GameDataService => gameDataService;

    public FieldGroups<Consumable> Effects { get; } = ItemFields.Effects(gameDataService);

    public TemplateItem[] Templates => field ??= [.. ItemTemplates.All.Select(x => new TemplateItem(x.Name, x.Description, x.Glyph, () => ApplyTemplate(x)))];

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

    // a new item, or one that does nothing yet, shows the templates in its effects
    public bool ShowsTemplateGallery
    {
        get;
        private set => SetField(ref field, value);
    }

    private int HitboxViewGrid => 144;

    private int AnchorBoxSize => 48;

    public ObservableCollection<Area> PreviewsHitboxes { get; } = [];

    public ObservableCollection<GridLine> PreviewGridLines { get; } = [];

    public double HitboxPreviewScale
    {
        get;
        private set => SetField(ref field, value);
    } = 1.0;

    public double HitboxPreviewOffsetX
    {
        get;
        private set => SetField(ref field, value);
    }

    public double HitboxPreviewOffsetY
    {
        get;
        private set => SetField(ref field, value);
    }

    protected override ObservableCollection<Consumable> EntityCollection => gameDataService.Consumables;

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
        LinkHitboxes();
        RefreshInsights();
        RefreshUsedBy();
        return Task.CompletedTask;
    }

    // other pages may have started or stopped dropping this item since it was last shown
    protected override Task LoadedAction()
    {
        RefreshInsights();
        RefreshUsedBy();
        return Task.CompletedTask;
    }

    // sets the picked item up as the template's kind. Its name, icon, description and animations stay
    private Task ApplyTemplate(ItemTemplate template)
    {
        if (SelectedEntity is not { } item) return Task.CompletedTask;

        Effects.ResetAll(item);
        ItemTemplates.ClearBasics(item);
        template.Apply(item, gameDataService.States);
        foreach (var key in template.Opens) Effects.Open(item, key);
        Effects.Refresh();
        LinkHitboxes();
        return Task.CompletedTask;
    }

    private void OnHitboxesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RefreshHitboxes();
        RefreshInsights();
    }

    #endregion

    #region Private methods

    private void RefreshInsights()
    {
        if (SelectedEntity is not { } item)
        {
            Summary = string.Empty;
            Problems = [];
            HasProblems = false;
            ShowsTemplateGallery = false;
            return;
        }

        Summary = ItemInsights.Describe(item, gameDataService);
        Problems = ItemInsights.Problems(item, gameDataService);
        HasProblems = Problems.Count > 0;
        ShowsTemplateGallery = Effects.IsBare && item.Hitboxes.Count == 0;
    }

    // who drops it only changes on other pages, so it's read when the item is picked or the page is shown
    private void RefreshUsedBy()
    {
        UsedBy = SelectedEntity is { } item ? ItemInsights.UsedBy(item, gameDataService) : string.Empty;
    }


    private void LinkHitboxes()
    {
        if (_trackedHitboxes is not null) _trackedHitboxes.CollectionChanged -= OnHitboxesCollectionChanged;
        _trackedHitboxes = SelectedEntity?.Hitboxes;
        if (_trackedHitboxes is not null) _trackedHitboxes.CollectionChanged += OnHitboxesCollectionChanged;
        RefreshHitboxes();
    }

    private void RefreshHitboxes()
    {
        PreviewsHitboxes.Clear();
        HitboxPreviewScale = 1.0;
        HitboxPreviewOffsetX = 0.0;
        HitboxPreviewOffsetY = 0.0;

        if (SelectedEntity is null)
        {
            RefreshGridLines();
            return;
        }

        foreach (var area in SelectedEntity.Hitboxes)
        {
            PreviewsHitboxes.Add(area);
        }

        var characterSprite = new Area { OffsetX = 0, OffsetY = 0, Width = AnchorBoxSize, Height = AnchorBoxSize };

        // include the full anchor box (0,0)-(AnchorBoxSize,AnchorBoxSize) so the caster marker always stays visible
        Area[] previews = [.. PreviewsHitboxes, characterSprite];
        var left = previews.Select(x => x.OffsetX).Min();
        var right = previews.Select(x => x.OffsetX + x.Width).Max();
        var top = previews.Select(x => x.OffsetY).Min();
        var bottom = previews.Select(x => x.OffsetY + x.Height).Max();

        var fullWidth = right - left;
        var fullHeight = bottom - top;
        var max = Math.Max(fullWidth, fullHeight);

        // with no hitboxes, keep the anchor centered instead of pinned to the top-left
        if (max <= 0)
        {
            HitboxPreviewScale = 1.0;
            HitboxPreviewOffsetX = (HitboxViewGrid - AnchorBoxSize) / 2.0;
            HitboxPreviewOffsetY = (HitboxViewGrid - AnchorBoxSize) / 2.0;
            RefreshGridLines();
            return;
        }

        var scale = HitboxViewGrid / (double) max;
        if (scale > 1.0)
        {
            HitboxPreviewOffsetX = (HitboxViewGrid - fullWidth) / 2.0 - left;
            HitboxPreviewOffsetY = (HitboxViewGrid - fullHeight) / 2.0 - top;
            HitboxPreviewScale = 1.0;
        }
        else
        {
            HitboxPreviewOffsetX = (HitboxViewGrid - fullWidth * scale) / 2.0 - left * scale;
            HitboxPreviewOffsetY = (HitboxViewGrid - fullHeight * scale) / 2.0 - top * scale;
            HitboxPreviewScale = scale;
        }

        RefreshGridLines();
    }

    private void RefreshGridLines()
    {
        PreviewGridLines.Clear();

        var scale = HitboxPreviewScale;
        if (scale <= 0) return;

        // grid lines are computed directly in preview (screen) coordinates so they always cover the whole preview
        var step = AnchorBoxSize * scale;
        if (step <= 0) return;

        var size = (double) HitboxViewGrid;

        // phase so a grid line falls exactly on the caster origin (content 0,0 -> screen offset)
        var startX = HitboxPreviewOffsetX % step;
        if (startX > 0) startX -= step;
        for (var x = startX; x <= size; x += step)
        {
            PreviewGridLines.Add(new GridLine(x, 0, x, size));
        }

        var startY = HitboxPreviewOffsetY % step;
        if (startY > 0) startY -= step;
        for (var y = startY; y <= size; y += step)
        {
            PreviewGridLines.Add(new GridLine(0, y, size, y));
        }
    }

    #endregion

    #region Fields

    private ObservableCollection<Area>? _trackedHitboxes;
    private bool _watchingGroups;

    #endregion
}
