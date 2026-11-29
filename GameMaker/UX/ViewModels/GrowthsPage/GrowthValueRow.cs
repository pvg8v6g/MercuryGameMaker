using GameLibrary.Models.Growths;
using MercuryLibrary.WinUI3Components;

namespace GameMaker.UX.ViewModels.GrowthsPage;

/// <summary>
/// One level of a growth's curve, edited in place: a made curve can be nudged level by level (a jump at level 10).
/// </summary>
public sealed class GrowthValueRow(Growth growth, int level, Action changed) : PropertyChangedUpdater
{
    public int Level => level;

    public string LevelText => $"Level {level}";

    public double Value
    {
        get => growth.GrowthValues.GetValueOrDefault(level);
        set
        {
            if (double.IsNaN(value)) return;
            var amount = Math.Max(0, (int) Math.Round(value));
            if (growth.GrowthValues.TryGetValue(level, out var old) && old == amount) return;

            growth.GrowthValues[level] = amount;
            OnPropertyChanged();
            changed();
        }
    }
}
