using System.Globalization;
using GameLibrary.Models;
using GameLibrary.Models.Fighter;
using GameLibrary.Services.GameData;

namespace GameLibrary.Dialogue;

/// <summary>
/// Answers dialogue's value tags and speakers from the database, with the game state left to the class above it: the
/// game answers from the running game, the editor's preview from its test values. A name can always be the database
/// Id instead.
/// </summary>
public abstract class DialogueValuesBase(IGameDataService gameDataService) : IDialogueValues
{
    // the database, for the classes above
    protected IGameDataService GameData { get; } = gameDataService;

    #region Game State

    protected abstract string Variable(string name);

    protected abstract bool Switch(string name);

    protected abstract int Money { get; }

    // how many of an item the party carries
    protected abstract int Count(Guid item);

    // the active party, leader first
    protected abstract IReadOnlyList<Guid> Party { get; }

    protected abstract string? MapName { get; }

    // the actor as they are now (renamed, levelled), the database actor when they've never joined
    protected abstract Fighter Current(Fighter actor);

    // {influence:Rusk} and {tier:Rusk}: nothing for an actor without influence (or with the module off)
    protected virtual DialogueValue? Influence(string? name) => null;

    protected virtual DialogueValue? Tier(string? name) => null;

    // {received}: the items the page has given and how many of each, in the order they were given
    protected virtual IReadOnlyList<(Guid Item, int Amount)> Received => [];

    /// <summary>The name an actor goes by now (the editor's preview can pretend they were renamed).</summary>
    public virtual string NameOf(Fighter actor) => actor.Name;

    #endregion

    #region Methods

    public DialogueValue? Value(string kind, string? name, string? property) => kind switch
    {
        DialogueTag.Var => new DialogueValue(Variable(name ?? string.Empty)),
        DialogueTag.Switch => new DialogueValue(Switch(name ?? string.Empty) ? "on" : "off"),
        DialogueTag.Actor => Fighter(name) is { } actor ? Property(actor, property) : null,
        DialogueTag.Party => PartyMember(name) is { } member ? Property(member, property) : null,
        DialogueTag.Item => ItemValue(name, property),
        DialogueTag.Money => new DialogueValue(Number(Money)),
        DialogueTag.Currency => new DialogueValue(GameData.GameSettings.MoneyName),
        DialogueTag.Arte => Named(GameData.Artes, name),
        DialogueTag.State => Named(GameData.States, name),
        DialogueTag.Enemy => Named(GameData.Enemies, name),
        DialogueTag.Class => Named(GameData.Disciplines, name),
        DialogueTag.Map => MapName is { } map ? new DialogueValue(map) : null,
        DialogueTag.Influence => Influence(name),
        DialogueTag.Tier => Tier(name),
        DialogueTag.Received => ReceivedValue(property),
        _ => null
    };

    public DialogueActor? Actor(string nameOrId) => Database(nameOrId) is { } actor
        ? new DialogueActor(actor.Guid, NameOf(Current(actor)), [.. actor.FaceExpressions.Select(x => x.Name)])
        : null;

    /// <summary>The actor a line's speaker is, as they are now, or null for a free speaker.</summary>
    public Fighter? Speaker(DialogueSpeaker speaker)
    {
        if (speaker.Tag is not { } tag) return Fighter(speaker.Name);

        var name = tag.NameTag is { } inner ? DialogueValues.Resolve(inner, this)?.Text : tag.Name;
        return tag.Kind switch
        {
            DialogueTag.Actor => Fighter(name),
            DialogueTag.Party => PartyMember(name),
            DialogueTag.Leader => PartyMember("1"),
            _ => null
        };
    }

    /// <summary>
    /// Who answers a question, as they are now, with their database actor (for the faces) and the face to show: the
    /// actor the question names, nobody for (no face), otherwise the party leader with their default face.
    /// </summary>
    public (Fighter Actor, Fighter? Database, DialogueSpeaker Speaker)? Chooser(DialogueQuestion question)
    {
        if (question.NoChooser) return null;

        var speaker = question.Chooser;
        var actor = speaker is null ? PartyMember("1") : Speaker(speaker);
        if (actor is null) return null;

        speaker ??= new DialogueSpeaker(actor.Name);
        return (actor, GameData.Actors.FirstOrDefault(x => x.Guid == actor.Guid), speaker);
    }

    /// <summary>The database actor (their faces and voice live there), by name or Id.</summary>
    public Fighter? Database(string? nameOrId) => Find(GameData.Actors, nameOrId);

    /// <summary>Everything the party could carry, for an Item question: consumables, ingredients, materials and equipment.</summary>
    public IEnumerable<BaseModel> AllItems() =>
        GameData.Consumables.Cast<BaseModel>()
            .Concat(GameData.Ingredients)
            .Concat(GameData.Materials)
            .Concat(GameData.Equipment);

    #endregion

    #region Private Methods

    private Fighter? Fighter(string? nameOrId) => Database(nameOrId) is { } actor ? Current(actor) : null;

    // {party:1} is the leader, counting from 1 in the active party
    private Fighter? PartyMember(string? place)
    {
        if (!int.TryParse(place, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) || index < 1) return null;
        var party = Party;
        if (index > party.Count) return null;
        return GameData.Actors.FirstOrDefault(x => x.Guid == party[index - 1]) is { } actor ? Current(actor) : null;
    }

    private DialogueValue? Property(Fighter actor, string? property)
    {
        var value = property switch
        {
            null => NameOf(actor),
            "nickname" => Nickname(actor),
            "level" => Number(actor.Level),
            "class" => GameData.Disciplines.FirstOrDefault(x => x.Guid == actor.DisciplineGuid)?.Name ?? string.Empty,
            "life" => Number(actor.Life),
            "maxlife" => Number(actor.MaxLife),
            "mana" => Number(actor.Mana),
            "maxmana" => Number(actor.MaxMana),
            "exp" => Number(actor.Experience),

            // any attribute by name (.power)
            _ => GameData.Attributes.FirstOrDefault(x => string.Equals(x.Name, property, StringComparison.OrdinalIgnoreCase)) is { } attribute
                ? Number(actor.Attributes.GetValueOrDefault(attribute.Guid))
                : null
        };

        return value is null ? null : new DialogueValue(value);
    }

    // read from the database, so games saved before it was set have it too. An actor without a nickname, or one renamed
    // in game (the nickname belongs to the old name), goes by their current name
    private string Nickname(Fighter actor)
    {
        var name = NameOf(actor);
        return GameData.Actors.FirstOrDefault(x => x.Guid == actor.Guid) is { } data && data.Name == name && !string.IsNullOrWhiteSpace(data.Nickname)
            ? data.Nickname.Trim()
            : name;
    }

    private DialogueValue? ItemValue(string? name, string? property)
    {
        if (Find(AllItems(), name) is not { } item) return null;
        return property == "count"
            ? new DialogueValue(Number(Count(item.Guid)))
            : new DialogueValue(item.Name, item.Icon);
    }

    // {received} lists what was given, each with its icon ("a Cherry Gel, a Rope and 2 Healing Herbs"),
    // {received.amount} is how many were given in all, {received.count} how many of them the party carries now
    private DialogueValue? ReceivedValue(string? property)
    {
        var items = AllItems().ToArray();
        var received = Received
            .Select(x => (Item: items.FirstOrDefault(item => item.Guid == x.Item), x.Amount))
            .Where(x => x.Item is not null)
            .Select(x => (Item: x.Item!, x.Amount))
            .ToArray();
        if (received.Length == 0) return null;

        return property switch
        {
            null => ReceivedList(received),
            "amount" => new DialogueValue(Number(received.Sum(x => x.Amount))),
            "count" => new DialogueValue(Number(received.Sum(x => Count(x.Item.Guid)))),
            _ => null
        };
    }

    private static DialogueValue ReceivedList(IReadOnlyList<(BaseModel Item, int Amount)> received)
    {
        List<DialogueValue> parts = [];
        for (var i = 0; i < received.Count; i++)
        {
            var (item, amount) = received[i];
            var joint = i == 0 ? string.Empty : i == received.Count - 1 ? " and " : ", ";
            parts.Add(new DialogueValue(joint + (amount == 1 ? Article(item.Name) : Number(amount)) + " "));
            parts.Add(new DialogueValue(amount == 1 ? item.Name : Plural(item.Name), item.Icon));
        }

        return new DialogueValue(string.Concat(parts.Select(x => x.Text)), null, parts);
    }

    private static string Article(string name) =>
        name.Length > 0 && "aeiouAEIOU".Contains(name[0]) ? "an" : "a";

    // the plural of an item's name for "2 Healing Herbs": the last word gets -s, -es or -ies, a name already ending in s is left
    private static string Plural(string name)
    {
        if (name.Length == 0 || name.EndsWith('s')) return name;
        if (name.EndsWith("ch") || name.EndsWith("sh") || name.EndsWith('x') || name.EndsWith('z')) return name + "es";
        if (name.Length > 1 && name.EndsWith('y') && !"aeiou".Contains(name[^2])) return name[..^1] + "ies";
        return name + "s";
    }

    private static DialogueValue? Named<T>(IEnumerable<T> models, string? name) where T : BaseModel =>
        Find(models, name) is { } model ? new DialogueValue(model.Name, model.Icon) : null;

    // by database Id when it's a number, otherwise by name ignoring capitals
    protected static T? Find<T>(IEnumerable<T> models, string? nameOrId) where T : BaseModel
    {
        if (string.IsNullOrWhiteSpace(nameOrId)) return null;
        var key = nameOrId.Trim();
        return int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)
            ? models.FirstOrDefault(x => x.Id == id)
            : models.FirstOrDefault(x => string.Equals(x.Name, key, StringComparison.OrdinalIgnoreCase));
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    #endregion
}
