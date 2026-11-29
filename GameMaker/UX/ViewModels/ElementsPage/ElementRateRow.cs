using GameLibrary.Models.Fighter;
using MercuryLibrary.WinUI3Components;

namespace GameMaker.UX.ViewModels.ElementsPage;

/// <summary>
/// One fighter's rate for the element the Elements page has picked, edited in place: 100% is normal damage, so a rate
/// of 100 isn't stored at all (the same as the Enemies and Actors pages leave it).
/// </summary>
public sealed class ElementRateRow(Fighter fighter, Guid element, string kind, Action changed) : PropertyChangedUpdater
{
    public string Name => fighter.Name;

    public string Kind => kind;

    public double Rate
    {
        get => fighter.Elements.GetValueOrDefault(element, 100);
        set
        {
            if (double.IsNaN(value)) value = 100;
            var rate = (int) Math.Round(value);
            if (rate == (int) Rate) return;

            if (rate == 100) fighter.Elements.Remove(element);
            else fighter.Elements[element] = rate;

            OnPropertyChanged();
            OnPropertyChanged(nameof(Meaning));
            changed();
        }
    }

    // what the rate does, beside the number
    public string Meaning => Rate switch
    {
        < 0 => "Healed by it",
        0 => "Immune",
        < 100 => "Resists",
        100 => "Normal",
        _ => "Weak"
    };
}
