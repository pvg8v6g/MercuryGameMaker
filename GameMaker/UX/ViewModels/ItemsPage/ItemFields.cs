using GameLibrary.Enumerations;
using GameLibrary.Models;
using GameLibrary.Models.Items;
using GameLibrary.Services.GameData;
using GameMaker.UX.ViewModels.ArtesPage;
using GameMaker.UX.ViewModels.Fields;
using GameMaker.UX.ViewModels.Rows;
using Attribute = GameLibrary.Models.Attributes.Attribute;
using GameMaker.UX.Resources;

namespace GameMaker.UX.ViewModels.ItemsPage;

/// <summary>
/// What the Items page edits, described once: the fixed Item group and the effects a consumable can be built from. An
/// item never misses and ignores Power, Defense and elements: its Life and Mana changes are a flat amount plus a
/// percent of the target's maximum. The game keeps damage positive and restoring negative; the page shows restoring
/// and hurting as their own effects, both positive. The keys are what templates open (<see cref="ItemTemplates"/>).
/// </summary>
public static class ItemFields
{
    #region Keys

    public const string RestoreLife = "restoreLife";
    public const string RestoreMana = "restoreMana";
    public const string Revive = "revive";
    public const string Damage = "damage";
    public const string DrainMana = "drainMana";
    public const string AddStates = "addStates";
    public const string RemoveStates = "removeStates";
    public const string ClearAll = "clearAll";
    public const string Attributes = "attributes";

    // the state a fallen fighter holds (the battle finds it by this name)
    public const string IncapacitatedName = "Incapacitated";

    #endregion

    #region Option names

    public static readonly (ItemUse, string, string?)[] Uses =
    [
        (ItemUse.Anywhere, "In battle and from the menu", null),
        (ItemUse.BattleOnly, "In battle", null),
        (ItemUse.MenuOnly, "Only from the menu", null),
        (ItemUse.None, "Never", "It can't be used: a key, a quest item, something to sell.")
    ];

    public static readonly (ItemSort, string, string?)[] Sorts =
    [
        (ItemSort.Consumable, "Consumable", null),
        (ItemSort.Food, "Food", null),
        (ItemSort.Keys, "Key", null),
        (ItemSort.Quest, "Quest", null),
        (ItemSort.Valuables, "Valuable", null),
        (ItemSort.Materials, "Material", null),
        (ItemSort.Weapon, "Weapon", null),
        (ItemSort.Armor, "Armor", null),
        (ItemSort.Other, "Other", null),
        (ItemSort.All, "Unsorted", "It only shows under All in the item menus.")
    ];

    #endregion

    #region Builders

    public static FieldGroups<Consumable> Effects(IGameDataService data)
    {
        var item = new FieldGroup<Consumable>("item", "Item", "Who it's for, where it can be used, and what it costs.", EngineIcons.Items)
            .Choice("Targets", "Who it lands on, inside its hitboxes (Area & Look).", x => x.EffectScope, (x, v) => x.EffectScope = v, ArteFields.Scopes)
            .Choice("Can Be Used", null, x => x.ItemUse, (x, v) => x.ItemUse = v, Uses)
            .Whole("Price", "What it costs in a shop.", x => x.Cost, (x, v) => x.Cost = v, min: 0)
            .Choice("Menu Category", "Which tab of the item menus it shows under.", x => x.Sort, (x, v) => x.Sort = v, Sorts)
            .Whole("Variance (%)", "How much each Life or Mana change can swing either way: 10 makes 100 anywhere from 90 to 110.", x => x.Variance, (x, v) => x.Variance = v, min: 0,
                max: 50, when: x => x.HpDamage != 0 || x.HpPercent != 0 || x.ManaDamage != 0 || x.ManaPercent != 0);

        var restoreLife = Amount(RestoreLife, "Restore Life", "Heals a set amount, a percent of the target's maximum Life, or both.", "", "Life",
            x => -x.HpDamage, (x, v) => x.HpDamage = -v, x => -x.HpPercent, (x, v) => x.HpPercent = -v, start: 50);

        var restoreMana = Amount(RestoreMana, "Restore Mana", "Gives back a set amount of mana, a percent of the target's maximum, or both.", EngineIcons.Mana, "Mana",
            x => -x.ManaDamage, (x, v) => x.ManaDamage = -v, x => -x.ManaPercent, (x, v) => x.ManaPercent = -v, start: 20);

        var damage = Amount(Damage, "Damage", "Hurts a set amount, a percent of the target's maximum Life, or both: a bomb. It ignores Defense.", EngineIcons.Damage, "Life",
            x => x.HpDamage, (x, v) => x.HpDamage = v, x => x.HpPercent, (x, v) => x.HpPercent = v, start: 50);

        var drainMana = Amount(DrainMana, "Drain Mana", "Takes away a set amount of mana, a percent of the target's maximum, or both.", EngineIcons.DrainMana, "Mana",
            x => x.ManaDamage, (x, v) => x.ManaDamage = v, x => x.ManaPercent, (x, v) => x.ManaPercent = v, start: 20);

        // getting a fallen fighter up is removing Incapacitated, which the battle finds by name
        Guid? Incapacitated() => data.States.FirstOrDefault(x => x.Name == IncapacitatedName)?.Guid;
        var revive = new FieldGroup<Consumable>(Revive, "Revive", "Gets a fallen fighter back up, with 1 Life unless it also restores some.", EngineIcons.Revive)
            .Effect(used: x => Incapacitated() is { } id && x.RemoveStates.Contains(id),
                add: x =>
                {
                    if (Incapacitated() is { } id && !x.RemoveStates.Contains(id)) x.RemoveStates.Add(id);
                },
                reset: x =>
                {
                    if (Incapacitated() is { } id) x.RemoveStates.Remove(id);
                });

        var addStates = new FieldGroup<Consumable>(AddStates, "Add States", "Puts states on the fighters it lands on: a buff, or poison from a dart.", "")
            .Chances("States", "Tick a state to add it. The number is its percent chance of going on.",
                new RecordRows<Consumable, ChanceRow<Consumable>>(data.States, x => new ChanceRow<Consumable>(x, c => c.AddStates, c => c.StateChances)))
            .Effect(used: x => x.AddStates.Count > 0, add: _ => { }, reset: x =>
            {
                x.AddStates.Clear();
                x.StateChances.Clear();
            });

        var removeStates = new FieldGroup<Consumable>(RemoveStates, "Remove States", "Cures states on the fighters it lands on: an antidote, a remedy.", EngineIcons.Heal)
            .Toggle("All Bad States", "Every state that isn't good (poisons, stuns, debuffs). It never gets a fallen fighter up: add Revive for that.",
                x => x.RemoveNegativeStates, (x, v) => x.RemoveNegativeStates = v)
            .Toggles("States", null, new RecordRows<Consumable, ToggleRow<Consumable>>(data.States, x => new ToggleRow<Consumable>(x, c => c.RemoveStates)))
            .Effect(used: x => x.RemoveNegativeStates || x.RemoveStates.Any(id => id != Incapacitated()), add: _ => { }, reset: x =>
            {
                var incapacitated = Incapacitated();
                x.RemoveStates.RemoveAll(id => id != incapacitated);
                x.RemoveNegativeStates = false;
            });

        var clearAll = new FieldGroup<Consumable>(ClearAll, "Clear Every State", "Takes off every state, good and bad, and gets a fallen fighter up.", EngineIcons.ClearStates)
            .Effect(used: x => x.ClearAllStates, add: x => x.ClearAllStates = true, reset: x => x.ClearAllStates = false);

        // Life and Mana aren't attributes of their own, so they get rows made from the game's names for them
        BaseModel[] stats =
        [
            new Attribute { Guid = data.LifeAttributeGuid, Name = data.GameSettings.LifeName, Icon = data.GameSettings.LifeIcon },
            new Attribute { Guid = data.ManaAttributeGuid, Name = data.GameSettings.ManaName, Icon = data.GameSettings.ManaIcon },
            .. data.Attributes
        ];
        var attributes = new FieldGroup<Consumable>(Attributes, "Attribute Boost", "Raises attributes for good (a seed or a tonic). It's saved with the item, but the game doesn't use it yet.", "")
            .Amounts("Attributes", null, new RecordRows<Consumable, AmountRow<Consumable>>(stats, x => new AmountRow<Consumable>(x, c => c.AttributeChanges, 0)), "How much each one goes up by.")
            .Effect(used: x => x.AttributeChanges.Count > 0, add: _ => { }, reset: x => x.AttributeChanges.Clear());

        return new FieldGroups<Consumable>(item, restoreLife, restoreMana, revive, removeStates, clearAll, addStates, damage, drainMana, attributes);
    }

    #endregion

    #region Helpers

    // a Life or Mana change shown positive: a flat amount and a percent of the maximum. Only the sign the effect is
    // about counts as using it, so restoring and hurting stay apart
    private static FieldGroup<Consumable> Amount(string key, string title, string description, string glyph, string stat,
        Func<Consumable, int> flat, Action<Consumable, int> setFlat, Func<Consumable, int> percent, Action<Consumable, int> setPercent, int start)
    {
        return new FieldGroup<Consumable>(key, title, description, glyph)
            .Whole($"{stat} (amount)", null, flat, setFlat, min: 0)
            .Whole($"{stat} (% of maximum)", null, percent, setPercent, min: 0, max: 100)
            .Effect(used: x => flat(x) > 0 || percent(x) > 0, add: x => setFlat(x, start), reset: x =>
            {
                if (flat(x) > 0) setFlat(x, 0);
                if (percent(x) > 0) setPercent(x, 0);
            });
    }

    #endregion
}
