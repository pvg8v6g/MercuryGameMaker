using GameLibrary.Enumerations;
using GameLibrary.Models;
using GameLibrary.Models.Items;
using GameLibrary.Services.GameData;
using GameLibrary.Utilities;
using GameLibrary.Utilities.Collections;

namespace GameMaker.UX.ViewModels.EquipmentPage;

/// <summary>
/// What the Equipment page says about a piece in plain words: what it does while it's worn, and what would stop it
/// working as meant.
/// </summary>
public static class EquipmentInsights
{
    /// <summary>
    /// "Worn as a Weapon. Strength +10, Defense +5. Fire 50%. Keeps off Poisoned. Attacks with Slash. Costs 300."
    /// </summary>
    public static string Describe(Equipment equipment, IGameDataService data)
    {
        var parts = new List<string> { $"Worn as {Article(equipment.EquipmentLocation.GetDisplayName())}." };

        var bonuses = Changes(equipment.AttributeStats, data.Attributes, 0, x => x > 0 ? $"+{x}" : x.ToString());
        if (bonuses.Count > 0) parts.Add(string.Join(", ", bonuses) + ".");

        var rates = Changes(equipment.ElementResist, data.Elements, 100, x => $"{x}%");
        if (rates.Count > 0) parts.Add("Element rates: " + string.Join(", ", rates) + ".");

        if (equipment.ResistAllStates) parts.Add("Keeps every state off.");
        else if (equipment.ResistStates.Count > 0) parts.Add($"Keeps off {string.Join(", ", equipment.ResistStates.Select(x => data.States.ById(x)?.Name ?? "?"))}.");

        if (equipment.Arte is { } arte) parts.Add($"Attacks with {data.Artes.ById(arte)?.Name ?? "a missing arte"}.");
        if (equipment.Disciplines.Count > 0) parts.Add($"Only for {string.Join(", ", equipment.Disciplines.Select(x => data.Disciplines.ById(x)?.Name ?? "?"))}.");

        parts.Add(equipment.Cost > 0 ? $"Costs {equipment.Cost}." : "Can't be bought.");
        return string.Join(" ", parts);
    }

    public static IReadOnlyList<string> Problems(Equipment equipment, IGameDataService data)
    {
        var problems = new List<string>();
        if (equipment.Arte is { } id)
        {
            if (data.Artes.ById(id) is null) problems.Add("Its attack arte is missing (it was deleted). Pick another under Attack Arte.");
            else if (equipment.EquipmentLocation != EquipmentLocation.Weapon) problems.Add("Only a weapon's attack arte is used, and this isn't worn as a weapon. Set Slot to Weapon, or remove Attack Arte.");
        }

        if (equipment.EquipmentLocation == EquipmentLocation.Weapon && equipment.Arte is null)
        {
            problems.Add("A weapon with no attack arte gives its wearer no weapon attack: their own artes move up a slot. Add Attack Arte.");
        }

        return problems;
    }

    private static List<string> Changes<T>(Dictionary<Guid, int> values, IEnumerable<T> records, int none, Func<int, string> shown) where T : BaseModel =>
        [.. records.Where(x => values.TryGetValue(x.Guid, out var value) && value != none).Select(x => $"{x.Name} {shown(values[x.Guid])}")];

    private static string Article(string word) => ("aeiouAEIOU".Contains(word[0]) ? "an " : "a ") + word;
}
