using GameLibrary.Models.Fighter;
using GameLibrary.Services.GameData;
using GameMaker.UX.ViewModels.EnemiesPage;
using GameMaker.UX.ViewModels.Fields;
using GameMaker.UX.ViewModels.Rows;

namespace GameMaker.UX.ViewModels.ActorsPage;

/// <summary>
/// What the Actors page's Stats tab edits, described once: the fixed Actor and Behavior groups, and what an actor can
/// add. An actor's Life, mana and attributes come from its discipline's growths at each level, so they only show here
/// for an actor with fixed stats.
/// </summary>
public static class ActorFields
{
    public static FieldGroups<Fighter> Effects(IGameDataService data)
    {
        var actor = new FieldGroup<Fighter>("actor", "Actor", "Its discipline and the level it joins at.", "")
            .Picker("Discipline", "Its class: its stats grow by the discipline's growths as it levels, and some equipment is only for some disciplines. It can change in game.",
                data.Disciplines, x => x.DisciplineGuid, (x, v) => x.DisciplineGuid = v, showIcons: true)
            .Whole("Starting Level", "The level it's at when it joins. It knows every arte it learns at or below this level.", x => x.Level, (x, v) => x.Level = v, min: 1)
            .Toggle("Fixed Stats", "Its Life, mana and attributes stay as set here instead of growing with its discipline.", x => x.StaticStats, (x, v) => x.StaticStats = v)
            .Whole(data.GameSettings.LifeName, null, x => x.MaxLife, (x, v) => x.MaxLife = v, min: 1, when: x => x.StaticStats)
            .Whole(data.GameSettings.ManaName, null, x => x.MaxMana, (x, v) => x.MaxMana = v, min: 0, when: x => x.StaticStats)
            .Amounts("Attributes", null, new RecordRows<Fighter, AmountRow<Fighter>>(data.Attributes, x => new AmountRow<Fighter>(x, f => f.Attributes, 0)),
                "Its value of each attribute, kept at every level.", when: x => x.StaticStats);

        var behavior = EnemyFields.Behavior("How the AI fights with it while the player isn't leading it. These are its battle options' starting values; the player can change them in game.")
            .Toggle("Uses Items", "The AI may use the items on the item keys for it.", x => x.CanUseItems, (x, v) => x.CanUseItems = v);

        return new FieldGroups<Fighter>(actor, behavior, EnemyFields.ElementRates(data), EnemyFields.StartStates(data));
    }
}
