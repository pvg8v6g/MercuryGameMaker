using GameLibrary.Models.Fighter;
using GameLibrary.Services.GameData;
using GameMaker.UX.ViewModels.Fields;
using GameMaker.UX.ViewModels.Rows;
using GameMaker.UX.Resources;

namespace GameMaker.UX.ViewModels.EnemiesPage;

/// <summary>
/// What the Enemies page's Stats tab edits, described once: the fixed Enemy, Stats and Behavior groups, and what an
/// enemy can add (element rates, states it starts with).
/// </summary>
public static class EnemyFields
{
    public static FieldGroups<Fighter> Effects(IGameDataService data)
    {
        var enemy = new FieldGroup<Fighter>("enemy", "Enemy", "Its level and what beating it gives the party.", EngineIcons.Enemies)
            .Whole("Level", null, x => x.Level, (x, v) => x.Level = v, min: 1)
            .Whole("Experience", "Experience the party gets for beating it.", x => x.Experience, (x, v) => x.Experience = v, min: 0)
            .Whole(data.GameSettings.MoneyName, "Money the party gets for beating it.", x => x.MonetaryValue, (x, v) => x.MonetaryValue = v, min: 0)
            .Toggle("Boss", "It gets its own health bar at the top of the battle screen.", x => x.Boss, (x, v) => x.Boss = v);

        var stats = new FieldGroup<Fighter>("stats", "Stats", "Its Life, mana and attributes.", "")
            .Whole(data.GameSettings.LifeName, null, x => x.MaxLife, (x, v) => x.MaxLife = v, min: 1)
            .Whole(data.GameSettings.ManaName, null, x => x.MaxMana, (x, v) => x.MaxMana = v, min: 0)
            .Amounts("Attributes", null, new RecordRows<Fighter, AmountRow<Fighter>>(data.Attributes, x => new AmountRow<Fighter>(x, f => f.Attributes, 0)),
                "Its base value of each attribute.");

        var behavior = Behavior("How it fights.");

        return new FieldGroups<Fighter>(enemy, stats, behavior, ElementRates(data), StartStates(data));
    }

    #region Shared with the Actors page

    // how a fighter fights: the AI reads these (for a party member they're its battle options' starting values)
    public static FieldGroup<Fighter> Behavior(string description) =>
        new FieldGroup<Fighter>("behavior", "Behavior", description, "")
            .Toggle("Healer", "Goes to hurt allies before it fights. Without this it still uses a heal it knows when an ally in reach needs it.", x => x.Healer, (x, v) => x.Healer = v)
            .Toggle("Flanks", "Tries to get behind whoever it's after. Hits from behind do more damage.", x => x.Flanks, (x, v) => x.Flanks = v)
            .Toggle("Flees Casters", "Walks away from enemies that are casting and stays 3 to 4 tiles off until the cast is done.", x => x.FleeDanger, (x, v) => x.FleeDanger = v);

    public static FieldGroup<Fighter> ElementRates(IGameDataService data) =>
        new FieldGroup<Fighter>("elements", "Element Rates", "Makes it weak or strong against elements.", EngineIcons.Element)
            .Amounts("Elements", null, new RecordRows<Fighter, AmountRow<Fighter>>(data.Elements, x => new AmountRow<Fighter>(x, f => f.Elements, 100, unit: "%")),
                "The share of an element's damage it takes, before equipment and states: 100 is normal, 50 is half, 200 is double. Below 0 heals it.")
            .Effect(used: x => x.Elements.Count > 0, add: _ => { }, reset: x => x.Elements.Clear());

    public static FieldGroup<Fighter> StartStates(IGameDataService data) =>
        new FieldGroup<Fighter>("startStates", "Starts With States", "It has these states from the start of every battle: a boss's ward, a slime's regeneration.", "")
            .Toggles("States", null, new RecordRows<Fighter, ToggleRow<Fighter>>(data.States, x => new ToggleRow<Fighter>(x, f => f.States)))
            .Effect(used: x => x.States.Count > 0, add: _ => { }, reset: x => x.States.Clear());

    #endregion
}
