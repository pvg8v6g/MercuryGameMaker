using System.Globalization;
using GameLibrary.Enumerations;
using GameLibrary.Models;
using GameLibrary.Models.States;
using GameLibrary.Services.GameData;
using GameLibrary.Utilities.Collections;

namespace GameMaker.UX.ViewModels.StatesPage;

/// <summary>
/// What the States page says about a state in plain words: what it does, what would stop it working as meant, and who
/// uses it.
/// </summary>
public static class StateInsights
{
    #region Summary

    /// <summary>
    /// What the state does: "A bad state that lasts 10s. Defense -20, -10%. Runs Poison Tick every 1s."
    /// </summary>
    public static string Describe(State state, IGameDataService data)
    {
        var parts = new List<string>();

        var kind = state.Friendly ? "A good state" : "A bad state";
        var lasts = state.Ticks > 0 ? $"lasts {Seconds(state.Ticks * state.TickInterval)}" : "lasts until it's removed";
        var opening = $"{kind} that {lasts}";
        if (state.Stackable) opening += $", stacking up to {state.MaxStacks} times";
        if (state.RemainsAfterBattle) opening += ", and stays after battle";
        parts.Add(opening + ".");

        var changes = Changes(state.AttributeChanges, state.AttributePercents, data.Attributes, 0, "");
        if (changes.Count > 0) parts.Add(string.Join(", ", changes) + ".");

        var rates = Changes(state.ElementChanges, new Dictionary<Guid, int>(), data.Elements, 100, "%");
        if (rates.Count > 0) parts.Add("Element rates: " + string.Join(", ", rates) + ".");

        if (state.TickArte is { } tick) parts.Add($"Runs {data.Artes.ById(tick)?.Name ?? "a missing arte"} every {Seconds(state.TickInterval)}.");
        if (state.StunLock) parts.Add(state.CanUseArtes ? "Roots the holder (it can still use artes)." : "Stuns the holder.");
        if (state.Silence) parts.Add("Silences.");
        if (state.Seal) parts.Add("Seals artes with a cast time.");
        if (state.NoItems) parts.Add("Blocks items.");
        if (state.MoveSpeed != 100) parts.Add($"Walks at {state.MoveSpeed}% speed.");
        if (state.CastSpeed != 100) parts.Add($"Casts take {state.CastSpeed}% as long.");
        if (state.DamageTaken != 100) parts.Add($"Takes {state.DamageTaken}% damage.");
        if (state.LifeSteal > 0) parts.Add($"Steals {state.LifeSteal}% of its damage as Life.");
        if (state.Reflect > 0) parts.Add($"Reflects {state.Reflect}% of the damage it takes.");
        if (state.Redirect > 0) parts.Add($"{state.Redirect}% of its damage goes to whoever applied it.");
        if (state.CantFall) parts.Add("Can't fall.");
        if (state.Unstoppable) parts.Add("Can't be knocked back.");
        if (state.Taunt) parts.Add("Taunts.");
        if (state.CantBeTargeted) parts.Add("Can't be targeted.");
        if (state.Fear) parts.Add("Fears.");
        if (state.Team == StateTeam.Source) parts.Add("Fights for whoever applied it.");
        if (state.Team == StateTeam.Neutral) parts.Add("Fights everyone.");
        if (state.AiControl) parts.Add("The AI takes control.");
        if (state.HealThreat != 100) parts.Add($"Healing builds {state.HealThreat}% Threat.");
        if (state.EndsOnDamage) parts.Add("Ends when hit.");
        if (state.EndsOnAction) parts.Add("Ends when the holder acts.");
        if (state.ResistStates.Count > 0) parts.Add($"Keeps off {Names(state.ResistStates, data.States)}.");

        return string.Join(" ", parts);
    }

    #endregion

    #region Problems

    public static IReadOnlyList<string> Problems(State state, IGameDataService data)
    {
        var problems = new List<string>();

        // a tick lands on the holder alone, whatever the arte's targets, so only a missing arte is a problem
        if (state.TickArte is { } id && data.Artes.ById(id) is null) problems.Add("Its tick arte is missing (it was deleted). Pick another under Over Time.");

        if (state.Fear && !state.EndsWhenSourceFalls) problems.Add("A fear runs from whoever applied it: tick Ends When Its Source Falls, or it keeps running after they fall.");
        if (state.Team == StateTeam.Source && !state.EndsWhenSourceFalls) problems.Add("A charm fights for whoever applied it: tick Ends When Its Source Falls, or it keeps fighting for nobody after they fall.");
        if (state.Taunt && !state.EndsWhenSourceFalls) problems.Add("A taunt draws enemies to whoever applied it: tick Ends When Its Source Falls so it ends when they fall.");

        return problems;
    }

    #endregion

    #region Used by

    public static string UsedBy(State state, IGameDataService data)
    {
        var users = new List<string>();
        foreach (var arte in data.Artes)
        {
            var roles = new List<string>();
            if (arte.AddStates.Contains(state.Guid)) roles.Add("adds");
            if (arte.UserStates.Contains(state.Guid)) roles.Add("gives the user");
            if (arte.RemoveStates.Contains(state.Guid)) roles.Add("removes");
            if (arte.BonusStates.Contains(state.Guid)) roles.Add("bonus");
            if (roles.Count > 0) users.Add($"{arte.Name} ({string.Join(", ", roles)})");
        }

        foreach (var item in data.Consumables)
        {
            if (item.AddStates.Contains(state.Guid)) users.Add($"{item.Name} (item, adds)");
            else if (item.RemoveStates.Contains(state.Guid)) users.Add($"{item.Name} (item, removes)");
        }

        users.AddRange(data.Equipment.Where(x => x.ResistStates.Contains(state.Guid)).Select(x => $"{x.Name} (equipment, keeps off)"));
        users.AddRange(data.States.Where(x => !ReferenceEquals(x, state) && x.ResistStates.Contains(state.Guid)).Select(x => $"{x.Name} (state, keeps off)"));

        return users.Count == 0 ? "Nothing uses it yet." : "Used by " + string.Join(", ", users) + ".";
    }

    #endregion

    #region Words

    private static List<string> Changes<T>(Dictionary<Guid, int> amounts, Dictionary<Guid, int> percents, IEnumerable<T> records, int none, string unit) where T : BaseModel
    {
        var changes = new List<string>();
        foreach (var record in records)
        {
            var parts = new List<string>();
            if (amounts.TryGetValue(record.Guid, out var amount) && amount != none) parts.Add(none == 0 ? Signed(amount) : amount + unit);
            if (percents.TryGetValue(record.Guid, out var percent) && percent != 0) parts.Add(Signed(percent) + "%");
            if (parts.Count > 0) changes.Add($"{record.Name} {string.Join(", ", parts)}");
        }

        return changes;
    }

    private static string Names<T>(IEnumerable<Guid> ids, System.Collections.ObjectModel.ObservableCollection<T> records) where T : BaseModel =>
        string.Join(", ", ids.Select(x => records.ById(x)?.Name ?? "?"));

    private static string Signed(int number) => number > 0 ? "+" + number : number.ToString();

    private static string Seconds(int updates) => Math.Round(updates / 60.0, 2).ToString(CultureInfo.InvariantCulture) + "s";

    #endregion
}
