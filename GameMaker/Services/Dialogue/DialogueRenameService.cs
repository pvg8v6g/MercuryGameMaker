using System.Text.RegularExpressions;
using GameLibrary.Dialogue;
using GameLibrary.Models;
using GameLibrary.Models.Actions;
using GameLibrary.Services.GameData;
using GameMaker.Services.Navigation;

namespace GameMaker.Services.Dialogue;

/// <summary>
/// Keeps Dialogue blocks in step with renames (DialogueSystem.md 8.4). The names of everything a Dialogue block can
/// name (actors, items, artes, states, enemies and classes) are remembered when the game loads and after each save.
/// Before the next save, anything renamed since is looked for in every Dialogue block, and the editor offers to change
/// the old name to the new one. References by Id never need it.
/// </summary>
public interface IDialogueRenameService
{
    /// <summary>Remembers every name as it is now: after loading and after saving.</summary>
    void Remember();

    /// <summary>Asks to update the Dialogue blocks that use a renamed thing's old name, and does it when told to.</summary>
    Task OfferUpdates();
}

public class DialogueRenameService(IGameDataService gameDataService, INavigationService navigationService) : IDialogueRenameService
{
    #region Fields

    private Dictionary<Guid, Named> _names = [];

    #endregion

    #region Methods

    public void Remember() => _names = Current().ToDictionary(x => x.Guid);

    public async Task OfferUpdates()
    {
        var renames = Current()
            .Where(x => _names.TryGetValue(x.Guid, out var old) && old.Name != x.Name && old.Name.Length > 0 && x.Name.Length > 0)
            .Select(x => new Rename(x.Kind, _names[x.Guid].Name, x.Name))
            .ToList();
        if (renames.Count == 0) return;

        // every block that would change, and what it becomes
        List<(DialogueAction Action, string Script)> changes = [];
        foreach (var action in DialogueActions())
        {
            var script = renames.Aggregate(action.Script, (text, rename) => rename.Apply(text));
            if (script != action.Script) changes.Add((action, script));
        }

        if (changes.Count == 0) return;

        var list = string.Join("\n", renames.Select(x => $"•  {x.Kind} \"{x.Old}\" is now \"{x.New}\""));
        var blocks = changes.Count == 1 ? "1 Dialogue block still uses" : $"{changes.Count} Dialogue blocks still use";
        var message = $"Since the last save:\n{list}\n\n{blocks} the old name. Update them to the new name? Lines written with an Id are already fine.";
        if (!await navigationService.Confirm("Update dialogue to the new names?", message, "Update")) return;

        foreach (var (action, script) in changes) action.Script = script;
    }

    #endregion

    #region Private Methods

    // everything a Dialogue block names, as it is now
    private IEnumerable<Named> Current()
    {
        foreach (var x in gameDataService.Actors) yield return new Named(x.Guid, RenameKind.Actor, x.Name ?? string.Empty);
        foreach (var x in gameDataService.Consumables) yield return new Named(x.Guid, RenameKind.Item, x.Name ?? string.Empty);
        foreach (var x in gameDataService.Ingredients) yield return new Named(x.Guid, RenameKind.Item, x.Name ?? string.Empty);
        foreach (var x in gameDataService.Materials) yield return new Named(x.Guid, RenameKind.Item, x.Name ?? string.Empty);
        foreach (var x in gameDataService.Equipment) yield return new Named(x.Guid, RenameKind.Item, x.Name ?? string.Empty);
        foreach (var x in gameDataService.Artes) yield return new Named(x.Guid, RenameKind.Arte, x.Name ?? string.Empty);
        foreach (var x in gameDataService.States) yield return new Named(x.Guid, RenameKind.State, x.Name ?? string.Empty);
        foreach (var x in gameDataService.Enemies) yield return new Named(x.Guid, RenameKind.Enemy, x.Name ?? string.Empty);
        foreach (var x in gameDataService.Disciplines) yield return new Named(x.Guid, RenameKind.Class, x.Name ?? string.Empty);
    }

    // every Dialogue block in the game: on map entities' pages, common entities' pages and conversations, at any depth
    private IEnumerable<DialogueAction> DialogueActions()
    {
        var entities = gameDataService.GameMaps.SelectMany(x => x.Entities).Concat(gameDataService.CommonEntities);
        return entities
            .SelectMany(x => x.Pages)
            .Select(x => x.Actions)
            .Concat(gameDataService.Conversations.Select(x => x.Actions))
            .SelectMany(PageActions.All)
            .OfType<DialogueAction>();
    }

    #endregion

    #region Types

    private enum RenameKind
    {
        Actor,
        Item,
        Arte,
        State,
        Enemy,
        Class
    }

    private sealed record Named(Guid Guid, RenameKind Kind, string Name);

    // one rename, and the places in a script its old name can be written
    private sealed record Rename(RenameKind Kind, string Old, string New)
    {
        // a name in a tag ends at the tag's end, a property, an option or a comparison
        private const string TagEnd = @"(?=\s*(?:[.}|,]|[<>=!]))";

        public string Apply(string script)
        {
            var old = Regex.Escape(Old);
            var replaced = script;

            switch (Kind)
            {
                case RenameKind.Actor:
                    // the speaker: **Rusk** at the start of a line, or Rusk (face): / Rusk: in the quick form
                    replaced = Regex.Replace(replaced, $@"(?m)^(\s*\*\*){old}(\*\*)", m => m.Groups[1].Value + New + m.Groups[2].Value);
                    replaced = Regex.Replace(replaced, $@"(?m)^(\s*){old}(?=\s*(?:\([^)\n]*\))?\s*:)", m => m.Groups[1].Value + New);

                    // the one answering a question: | Tavren (sheepish), | **Tavren**
                    replaced = Regex.Replace(replaced, $@"([|·]\s*\*\*){old}(\*\*)", m => m.Groups[1].Value + New + m.Groups[2].Value);
                    replaced = Regex.Replace(replaced, $@"([|·]\s*){old}(?=\s*(?:\(|$|\|))", m => m.Groups[1].Value + New, RegexOptions.Multiline);

                    // {Rusk}, {Rusk.nickname}, {actor:Rusk.level}, {influence:Rusk}, {tier:Rusk}, {if influence:Rusk >= 40}
                    replaced = Regex.Replace(replaced, $@"\{{{old}(?=\s*[}}.|])", _ => "{" + New);
                    replaced = Tag(replaced, old, DialogueTag.Actor, DialogueTag.Influence, DialogueTag.Tier);
                    break;
                case RenameKind.Item:
                    replaced = Tag(replaced, old, DialogueTag.Item);
                    break;
                case RenameKind.Arte:
                    replaced = Tag(replaced, old, DialogueTag.Arte);
                    break;
                case RenameKind.State:
                    replaced = Tag(replaced, old, DialogueTag.State);
                    break;
                case RenameKind.Enemy:
                    replaced = Tag(replaced, old, DialogueTag.Enemy);
                    break;
                case RenameKind.Class:
                    replaced = Tag(replaced, old, DialogueTag.Class);
                    break;
            }

            return replaced;
        }

        // kind:Old inside a tag or an {if}, followed by the tag's end
        private string Tag(string script, string old, params string[] kinds)
        {
            var pattern = $@"(\b(?:{string.Join("|", kinds)})\s*:\s*){old}{TagEnd}";
            return Regex.Replace(script, pattern, m => m.Groups[1].Value + New, RegexOptions.IgnoreCase);
        }
    }

    #endregion
}
