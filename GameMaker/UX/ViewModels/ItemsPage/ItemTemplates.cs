using GameLibrary.Enumerations;
using GameLibrary.Models.Areas;
using GameLibrary.Models.Items;
using GameLibrary.Models.States;
using GameMaker.UX.Resources;

namespace GameMaker.UX.ViewModels.ItemsPage;

/// <summary>
/// A starting point for a consumable: a common kind (Potion, Antidote, Bomb ...) with its targets, price, effects and
/// hitboxes set. The name, icon, description and animations are left as they are. <see cref="Opens"/> are effects it
/// shows with nothing set yet (the states to cure still need ticking).
/// </summary>
public sealed record ItemTemplate(string Name, string Description, string Glyph, Action<Consumable, IReadOnlyList<State>> Apply, string[] Opens);

public static class ItemTemplates
{
    #region Constants

    private const int Tile = 48;

    #endregion

    public static IReadOnlyList<ItemTemplate> All { get; } =
    [
        new("Potion", "Heals the user 50 Life.", "", (x, _) =>
        {
            Basics(x, EffectScope.Self, ItemUse.Anywhere, ItemSort.Consumable, price: 50);
            x.HpDamage = -50;
        }, []),

        new("Strong Potion", "Heals the user 30% of their Life.", "", (x, _) =>
        {
            Basics(x, EffectScope.Self, ItemUse.Anywhere, ItemSort.Consumable, price: 150);
            x.HpPercent = -30;
        }, []),

        new("Mana Potion", "Gives the user back 20 mana.", EngineIcons.Mana, (x, _) =>
        {
            Basics(x, EffectScope.Self, ItemUse.Anywhere, ItemSort.Consumable, price: 100);
            x.ManaDamage = -20;
        }, []),

        new("Elixir", "Fully restores the user's Life and mana.", EngineIcons.Elixir, (x, _) =>
        {
            Basics(x, EffectScope.Self, ItemUse.Anywhere, ItemSort.Consumable, price: 1000);
            x.HpPercent = -100;
            x.ManaPercent = -100;
        }, []),

        new("Group Heal", "Heals every ally around the user 30 Life.", EngineIcons.Heal, (x, _) =>
        {
            Basics(x, EffectScope.Allies, ItemUse.BattleOnly, ItemSort.Consumable, price: 250);
            x.HpDamage = -30;
            Around(x);
        }, []),

        new("Cure", "Cures one state on the user. Tick it under Remove States.", EngineIcons.Heal, (x, _) =>
        {
            Basics(x, EffectScope.Self, ItemUse.Anywhere, ItemSort.Consumable, price: 30);
        }, [ItemFields.RemoveStates]),

        new("Remedy", "Takes every bad state off the user.", EngineIcons.Heal, (x, _) =>
        {
            Basics(x, EffectScope.Self, ItemUse.Anywhere, ItemSort.Consumable, price: 200);
            x.RemoveNegativeStates = true;
        }, []),

        new("Revive", "Gets a fallen ally next to the user back up with 25% Life.", EngineIcons.Revive, (x, states) =>
        {
            Basics(x, EffectScope.DeadAlly, ItemUse.Anywhere, ItemSort.Consumable, price: 500);
            if (states.FirstOrDefault(s => s.Name == ItemFields.IncapacitatedName) is { } fallen) x.RemoveStates.Add(fallen.Guid);
            x.HpPercent = -25;
            Around(x);
        }, []),

        new("Bomb", "Hurts every enemy around the user 80 Life. Only in battle.", EngineIcons.Bomb, (x, _) =>
        {
            Basics(x, EffectScope.Enemies, ItemUse.BattleOnly, ItemSort.Consumable, price: 120);
            x.HpDamage = 80;
            Around(x);
        }, []),

        new("Key Item", "Can't be used or sold: a key, a letter, a quest item.", "", (x, _) =>
        {
            Basics(x, EffectScope.Self, ItemUse.None, ItemSort.Keys, price: 0);
        }, []),

        new("Blank", "Nothing at all: build it from scratch.", "", (x, _) => Basics(x, EffectScope.Self, ItemUse.Anywhere, ItemSort.Consumable, price: 0), [])
    ];

    /// <summary>
    /// Puts the Item group and the hitboxes back to a new consumable's, ready for a template. The effects are turned
    /// off by the page.
    /// </summary>
    public static void ClearBasics(Consumable item)
    {
        var fresh = new Consumable();
        item.EffectScope = fresh.EffectScope;
        item.ItemUse = fresh.ItemUse;
        item.Sort = fresh.Sort;
        item.Cost = fresh.Cost;
        item.Variance = fresh.Variance;
        item.Hitboxes.Clear();
    }

    private static void Basics(Consumable item, EffectScope scope, ItemUse use, ItemSort sort, int price)
    {
        item.EffectScope = scope;
        item.ItemUse = use;
        item.Sort = sort;
        item.Cost = price;
    }

    // the eight tiles around the user and their own
    private static void Around(Consumable item)
    {
        item.Hitboxes.Add(new Area { OffsetX = -Tile, OffsetY = -Tile, Width = Tile * 3, Height = Tile * 3 });
    }
}
