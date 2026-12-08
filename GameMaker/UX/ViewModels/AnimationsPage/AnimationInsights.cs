using GameLibrary.Models.Animations;
using GameLibrary.Services.GameData;

namespace GameMaker.UX.ViewModels.AnimationsPage;

/// <summary>
/// What the Animations page says about an animation in plain words: how long it plays and what's in it, what would stop
/// part of it showing (a sheet, effect or sound file that's gone), and who plays it. One frame is one update of the
/// game, 60 a second (see AnimationSystem in the engine).
/// </summary>
public static class AnimationInsights
{
    private const double FramesPerSecond = 60;

    public static string Describe(Animation animation)
    {
        var last = animation.LastFrame();
        if (last < 1) return "Empty: nothing happens on any frame yet. Pick a sheet on the left and click the preview to place cells, or add a sound.";

        var parts = new List<string> { $"{last} {(last == 1 ? "frame" : "frames")}, about {last / FramesPerSecond:0.0#} seconds." };

        var sheets = animation.Effects.Select(x => x.Name).OfType<string>().Distinct().ToArray();
        if (animation.Effects.Count > 0) parts.Add($"{animation.Effects.Count} {(animation.Effects.Count == 1 ? "cell" : "cells")} from {string.Join(", ", sheets)}.");

        var extras = new List<string>();
        Count(extras, animation.TargetTints.Count, "tint");
        Count(extras, animation.Effekseers.Count, "Effekseer effect");
        Count(extras, animation.Shockwaves.Count, "shockwave");
        Count(extras, animation.Lightnings.Count, "lightning bolt", "lightning bolts");
        Count(extras, animation.HeatHazes.Count, "heat haze", "heat hazes");
        Count(extras, animation.Smokes.Count, "smoke cloud");
        Count(extras, animation.Sounds.Count, "sound");
        if (extras.Count > 0) parts.Add($"Also has {Join(extras)}.");

        if (animation.PlaysBehind) parts.Add("Drawn behind every character and prop.");
        return string.Join(" ", parts);
    }

    // sheets, effects and sounds are files: the lists of what's there now
    public static IReadOnlyList<string> Problems(Animation animation, IReadOnlyCollection<string> sheets, IReadOnlyCollection<string> effekseers, IReadOnlyCollection<string> sounds)
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(animation.Name)) problems.Add("It has no name, so it can't be told apart where animations are picked. Name it above.");

        var lostSheets = animation.Effects.Select(x => x.Name).OfType<string>().Distinct().Where(x => !sheets.Contains(x, StringComparer.OrdinalIgnoreCase)).ToArray();
        if (lostSheets.Length > 0) problems.Add($"{Join(lostSheets)} {(lostSheets.Length == 1 ? "isn't" : "aren't")} in the Animations folder any more, so {(lostSheets.Length == 1 ? "its cells don't" : "their cells don't")} show.");

        var lostEffects = animation.Effekseers.Select(x => x.File).OfType<string>().Distinct().Where(x => !effekseers.Contains(x, StringComparer.OrdinalIgnoreCase)).ToArray();
        if (lostEffects.Length > 0) problems.Add($"The Effekseer {(lostEffects.Length == 1 ? "effect" : "effects")} {Join(lostEffects)} can't be found, so {(lostEffects.Length == 1 ? "it doesn't" : "they don't")} play.");

        var lostSounds = animation.Sounds.Select(x => x.Name).OfType<string>().Distinct().Where(x => !sounds.Contains(x, StringComparer.OrdinalIgnoreCase)).ToArray();
        if (lostSounds.Length > 0) problems.Add($"The {(lostSounds.Length == 1 ? "sound" : "sounds")} {Join(lostSounds)} {(lostSounds.Length == 1 ? "isn't" : "aren't")} in the SFX folder, so {(lostSounds.Length == 1 ? "it doesn't" : "they don't")} play.");

        if (animation.Sounds.Any(x => string.IsNullOrEmpty(x.Name))) problems.Add("A frame has a sound with no file picked. Pick one, or take the sound off that frame.");
        return problems;
    }

    public static string UsedBy(Animation animation, IGameDataService data)
    {
        var id = animation.Guid;
        var users = data.Artes.Where(x => x.CastAnimation == id || x.CasterAnimation == id || x.TargetAnimation == id).Select(x => $"{x.Name} (arte)").ToList();
        users.AddRange(data.Consumables.Where(x => x.CasterAnimation == id || x.TargetAnimation == id).Select(x => $"{x.Name} (item)"));
        users.AddRange(data.States.Where(x => x.TickAnimation == id).Select(x => $"{x.Name} (state)"));
        users.AddRange(data.Elements.Where(x => x.CastAnimation == id).Select(x => $"{x.Name} casts (element)"));
        if (data.GameSettings.CastAnimation == id) users.Add("casts with no other cast animation (generic)");
        if (data.GameSettings.VictoryAnimation == id) users.Add("the victory banner");
        if (data.GameSettings.DefeatAnimation == id) users.Add("the defeat banner");

        if (users.Count == 0) return "No arte, item, state, cast or battle banner uses it. Map events may still play it.";
        return users.Count <= 8 ? $"Used by {string.Join(", ", users)}." : $"Used by {string.Join(", ", users.Take(8))} and {users.Count - 8} more.";
    }

    private static void Count(List<string> parts, int count, string one, string? many = null)
    {
        if (count > 0) parts.Add(count == 1 ? $"{("aeiouAEIOU".Contains(one[0]) ? "an" : "a")} {one}" : $"{count} {many ?? one + "s"}");
    }

    private static string Join(IReadOnlyList<string> parts) =>
        parts.Count == 1 ? parts[0] : $"{string.Join(", ", parts.Take(parts.Count - 1))} and {parts[^1]}";
}
