using System.Collections.ObjectModel;
using GameLibrary.Commands;
using GameLibrary.Models.Growths;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Json;
using GameLibrary.Utilities.Calculations;
using GameMaker.UX.ViewModels.Fields;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;
using GameMaker.UX.Resources;

namespace GameMaker.UX.ViewModels.GrowthsPage;

/// <summary>
/// The Growths page: a card saying where the curve starts and ends and who uses it, over the shape (start, end, how
/// early it grows) that Make the Curve turns into a value for every level, the chart, and those values to nudge one by
/// one. The game's level cap and experience curve sit in their own card, since they're for the whole game.
/// </summary>
public partial class GrowthsPageViewModel(IGameDataService gameDataService, IJsonService jsonService) : BaseViewModel<Growth>(jsonService)
{
    #region Properties

    public IGameDataService GameDataService => gameDataService;

    protected override ObservableCollection<Growth> EntityCollection => gameDataService.Growths;

    // the value at level 1
    public double Start
    {
        get;
        set => SetField(ref field, value);
    } = 10;

    // the value at the level cap
    public double End
    {
        get;
        set => SetField(ref field, value);
    } = 250;

    // how early it grows: -1 is slow at first and fast near the cap, 0 is a straight line, 1 is fast at first
    public double Curve
    {
        get;
        set => SetField(ref field, value);
    } = 0;

    public IReadOnlyList<GrowthValueRow> Rows
    {
        get;
        private set => SetField(ref field, value);
    } = [];

    public IReadOnlyList<TemplateItem> Templates => field ??=
    [
        Template("Life", "Plenty to start with, and up to ten times that at the cap.", "\uE95E", 100, 1000, 0.2),
        Template("Mana", "A small pool that grows steadily.", EngineIcons.Mana, 20, 300, 0),
        Template("Main Attribute", "What the discipline is best at: a strong start and a high top.", "\uE734", 12, 250, 0),
        Template("Minor Attribute", "Something it's not built for: low all the way.", "\uE738", 5, 120, 0),
        Template("Late Bloomer", "Weak early on, catching up fast near the cap.", "\uE74A", 5, 300, -0.8),
        Template("Early Peak", "Strong early on, flattening out near the cap.", "\uE7C1", 20, 200, 0.8)
    ];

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

    // the whole game's level cap (Settings\GameSettings.data), shown here because growths are made up to it
    public double LevelCap
    {
        get => gameDataService.LevelCap;
        set
        {
            if (double.IsNaN(value) || (int) value == gameDataService.LevelCap) return;

            gameDataService.LevelCap = (int) value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ExperiencePreview));
            UpdateAxes();
            RefreshInsights();
        }
    }

    // the experience formula (Settings\GameSettings.data): total to reach a level is Base * (level - 1) ^ Exponent
    public double ExperienceBase
    {
        get => gameDataService.ExperienceBase;
        set
        {
            if (double.IsNaN(value) || (int) value == gameDataService.ExperienceBase) return;

            gameDataService.ExperienceBase = (int) value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ExperiencePreview));
        }
    }

    public double ExperienceExponent
    {
        get => gameDataService.ExperienceExponent;
        set
        {
            if (double.IsNaN(value) || value == gameDataService.ExperienceExponent) return;

            gameDataService.ExperienceExponent = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ExperiencePreview));
        }
    }

    public string ExperiencePreview
    {
        get
        {
            var cap = gameDataService.LevelCap;
            return $"Reaching level 2 takes {gameDataService.ExperienceForLevel(2):N0} experience in all, level {cap / 2} takes {gameDataService.ExperienceForLevel(cap / 2):N0}, and level {cap} takes {gameDataService.ExperienceForLevel(cap):N0}.";
        }
    }

    public ISeries[] Series { get; set; } = [];

    public Axis[] XAxes { get; set; } =
    [
        new Axis
        {
            Name = "Level", MinLimit = 0, MaxLimit = 99, LabelsPaint = new SolidColorPaint(SKColors.White),
            NamePaint = new SolidColorPaint(SKColors.White), SeparatorsPaint = new SolidColorPaint(SKColors.Gray.WithAlpha(50), 0.5f)
        }
    ];

    public Axis[] YAxes { get; set; } =
    [
        new Axis
        {
            Name = "Value", MinStep = 10, LabelsPaint = new SolidColorPaint(SKColors.White), NamePaint = new SolidColorPaint(SKColors.White),
            SeparatorsPaint = new SolidColorPaint(SKColors.Gray.WithAlpha(50), 0.5f)
        }
    ];

    #endregion

    #region Relays

    public RelayCommand RenderCommand => new(RenderAction);

    public RelayCommand<string?> CurvePresetCommand => new(x => Curve = double.TryParse(x, System.Globalization.CultureInfo.InvariantCulture, out var curve) ? curve : 0);

    #endregion

    #region Actions

    protected override Task LoadedAction()
    {
        OnPropertyChanged(nameof(LevelCap));
        OnPropertyChanged(nameof(ExperienceBase));
        OnPropertyChanged(nameof(ExperienceExponent));
        OnPropertyChanged(nameof(ExperiencePreview));
        UpdateAxes();
        RefreshInsights();
        return Task.CompletedTask;
    }

    protected override async Task OnSelectedIndexChanged(int index)
    {
        await base.OnSelectedIndexChanged(index);

        // the shape boxes start out as the picked curve's own ends, so making it again keeps them
        if (SelectedEntity is { GrowthValues.Count: > 0 } growth)
        {
            Start = GrowthInsights.At(growth, 1);
            End = GrowthInsights.At(growth, Math.Max(1, gameDataService.LevelCap));
        }

        UpdateAxes();
        UpdateRows();
        UpdateChart();
        RefreshInsights();
    }

    private void RenderAction()
    {
        if (SelectedEntity is null) return;

        SelectedEntity.GrowthValues.Clear();
        var lower = double.IsNaN(Start) ? 10 : Start;
        var upper = double.IsNaN(End) ? 250 : End;

        // a little randomness, so two growths made with the same shape aren't identical
        var v = -Curve;
        var rate = Calculations.RandomBetween(v - 0.125, v + 0.125);

        var levelCap = gameDataService.LevelCap;
        for (var x = 0; x <= levelCap; x++)
        {
            var y = (int) Calculations.GetLevelValue(x, rate, lower, upper, levelCap);
            y = Math.Max(y, 0);
            if (SelectedEntity.GrowthValues.TryGetValue(x - 1, out var previous) && previous > y)
            {
                y = previous;
            }

            SelectedEntity.GrowthValues[x] = y;
        }

        UpdateRows();
        UpdateChart();
        RefreshInsights();
    }

    #endregion

    #region Private Methods

    // the level axis runs to the game's level cap, with a line every 10 levels (every 20 past 100)
    private void UpdateAxes()
    {
        var levelCap = gameDataService.LevelCap;
        var step = levelCap > 100 ? 20 : 10;
        var customSeparators = Enumerable.Range(0, levelCap / step + 1).Select(x => (double) (x * step)).Append(levelCap).Distinct().ToArray();

        XAxes =
        [
            new Axis
            {
                Name = "Level", MinLimit = 0, MaxLimit = levelCap, LabelsPaint = new SolidColorPaint(SKColors.White),
                NamePaint = new SolidColorPaint(SKColors.White), CustomSeparators = customSeparators,
                SeparatorsPaint = new SolidColorPaint(SKColors.Gray.WithAlpha(50), 0.5f)
            }
        ];
        YAxes =
        [
            new Axis
            {
                Name = "Value", MinStep = 10, LabelsPaint = new SolidColorPaint(SKColors.White), NamePaint = new SolidColorPaint(SKColors.White),
                SeparatorsPaint = new SolidColorPaint(SKColors.Gray.WithAlpha(50), 0.5f)
            }
        ];
        OnPropertyChanged(nameof(XAxes));
        OnPropertyChanged(nameof(YAxes));
    }

    private TemplateItem Template(string name, string description, string glyph, double start, double end, double curve) =>
        new(name, description, glyph, () =>
        {
            Start = start;
            End = end;
            Curve = curve;
            RenderAction();
            return Task.CompletedTask;
        });

    private void UpdateRows()
    {
        Rows = SelectedEntity is { } growth
            ? growth.GrowthValues.Keys.Where(x => x >= 1).Order().Select(x => new GrowthValueRow(growth, x, OnValueEdited)).ToArray()
            : [];
    }

    private void OnValueEdited()
    {
        UpdateChart();
        RefreshInsights();
    }

    private void RefreshInsights()
    {
        if (SelectedEntity is not { } growth)
        {
            Summary = string.Empty;
            Problems = [];
            HasProblems = false;
            UsedBy = string.Empty;
            return;
        }

        Summary = GrowthInsights.Describe(growth, gameDataService);
        Problems = GrowthInsights.Problems(growth, gameDataService);
        HasProblems = Problems.Count > 0;
        UsedBy = GrowthInsights.UsedBy(growth, gameDataService);
    }

    private void UpdateChart()
    {
        if (SelectedEntity is null || SelectedEntity.GrowthValues.Count == 0)
        {
            Series = [];
            OnPropertyChanged(nameof(Series));
            return;
        }

        var orderedValues = SelectedEntity.GrowthValues.OrderBy(x => x.Key).ToList();
        var values = orderedValues.Select(x => x.Value).ToArray();

        Series =
        [
            new LineSeries<int>
            {
                Values = values,
                Fill = new SolidColorPaint(new SKColor(231, 7, 86).WithAlpha(100)),
                Stroke = new SolidColorPaint(new SKColor(231, 7, 86), 2),
                GeometrySize = 0,
                LineSmoothness = 0.5f,
                Name = SelectedEntity.Name
            }
        ];

        OnPropertyChanged(nameof(Series));
    }

    #endregion
}
