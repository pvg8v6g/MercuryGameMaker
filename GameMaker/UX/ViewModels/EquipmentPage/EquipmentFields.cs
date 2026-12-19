using GameLibrary.Enumerations;
using GameLibrary.Models.Items;
using GameLibrary.Services.GameData;
using GameLibrary.Utilities;
using GameMaker.UX.ViewModels.Fields;
using GameMaker.UX.ViewModels.ItemsPage;
using GameMaker.UX.ViewModels.Rows;
using GameMaker.UX.Resources;

namespace GameMaker.UX.ViewModels.EquipmentPage;

/// <summary>
/// What the Equipment page edits, described once: the fixed Equipment group and what a piece can add while it's worn.
/// </summary>
public static class EquipmentFields
{
    public static FieldGroups<Equipment> Effects(IGameDataService data)
    {
        var slots = Enum.GetValues<EquipmentLocation>().Select(x => (x, x.GetDisplayName(), (string?) null));

        var equipment = new FieldGroup<Equipment>("equipment", "Equipment", "Where it's worn and what it costs.", EngineIcons.Equipment)
            .Choice("Slot", null, x => x.EquipmentLocation, (x, v) => x.EquipmentLocation = v, slots)
            .Whole("Price", "What it costs in a shop.", x => x.Cost, (x, v) => x.Cost = v, min: 0)
            .Choice("Menu Category", "Which tab of the item menus it shows under.", x => x.Sort, (x, v) => x.Sort = v, ItemFields.Sorts);

        var attributes = new FieldGroup<Equipment>("attributes", "Attribute Bonuses", "Raises or lowers attributes while it's worn.", "")
            .Amounts("Attributes", null, new RecordRows<Equipment, AmountRow<Equipment>>(data.Attributes, x => new AmountRow<Equipment>(x, e => e.AttributeStats, 0)),
                "Added to the attribute while it's worn: 10 is 10 more, -5 is 5 less.")
            .Effect(used: x => x.AttributeStats.Count > 0, add: _ => { }, reset: x => x.AttributeStats.Clear());

        var elements = new FieldGroup<Equipment>("elements", "Element Rates", "Makes the wearer weaker or stronger against elements.", EngineIcons.Element)
            .Amounts("Elements", null, new RecordRows<Equipment, AmountRow<Equipment>>(data.Elements, x => new AmountRow<Equipment>(x, e => e.ElementResist, 100, unit: "%")),
                "The rate it sets, added to the wearer's others: 100 is no change, 50 takes 50 points off, 150 adds 50. A total below 0 heals.")
            .Effect(used: x => x.ElementResist.Count > 0, add: _ => { }, reset: x => x.ElementResist.Clear());

        var keepsStatesOff = new FieldGroup<Equipment>("keepsStatesOff", "Keeps States Off", "States can't be put on the wearer: a ring against poison.", EngineIcons.KeepStatesOff)
            .Toggle("Every State", "No state at all can be put on the wearer, good or bad.", x => x.ResistAllStates, (x, v) => x.ResistAllStates = v)
            .Toggles("States", null, new RecordRows<Equipment, ToggleRow<Equipment>>(data.States, x => new ToggleRow<Equipment>(x, e => e.ResistStates)),
                when: x => !x.ResistAllStates)
            .Effect(used: x => x.ResistAllStates || x.ResistStates.Count > 0, add: _ => { }, reset: x =>
            {
                x.ResistAllStates = false;
                x.ResistStates.Clear();
            });

        var attack = new FieldGroup<Equipment>("attack", "Attack Arte", "The arte its wearer attacks with: the first arte slot in battle. Only a weapon's is used.", EngineIcons.AttackArte)
            .Picker("Arte", null, data.Artes, x => x.Arte, (x, v) => x.Arte = v, showIcons: true)
            .Effect(used: x => x.Arte is not null, add: _ => { }, reset: x => x.Arte = null);

        var disciplines = new FieldGroup<Equipment>("disciplines", "Only Some Disciplines", "Only fighters of the ticked disciplines can wear it. Without this, anyone can.", EngineIcons.Disciplines)
            .Toggles("Disciplines", null, new RecordRows<Equipment, ToggleRow<Equipment>>(data.Disciplines, x => new ToggleRow<Equipment>(x, e => e.Disciplines)))
            .Effect(used: x => x.Disciplines.Count > 0, add: _ => { }, reset: x => x.Disciplines.Clear());

        return new FieldGroups<Equipment>(equipment, attributes, elements, keepsStatesOff, attack, disciplines);
    }
}
