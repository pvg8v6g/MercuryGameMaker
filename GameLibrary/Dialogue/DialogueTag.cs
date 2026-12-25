namespace GameLibrary.Dialogue;

/// <summary>
/// A value tag as written (DialogueSystem.md 8.4): {kind:name.property|option|option}. The name is a database name or
/// Id, or another tag ({item:{var:picked}}). Options are the fallback ({var:nickname|stranger}) or, for a switch, the
/// words for on and off ({switch:gate_open|open|shut}).
/// </summary>
public sealed record DialogueTag(
    string Kind,
    string? Name,
    DialogueTag? NameTag,
    string? Property,
    IReadOnlyList<string> Options,
    string Raw,
    int Line)
{
    public const string Var = "var";
    public const string Switch = "switch";
    public const string Actor = "actor";
    public const string Party = "party";
    public const string Leader = "leader";
    public const string Item = "item";
    public const string Money = "money";
    public const string Currency = "currency";
    public const string Arte = "arte";
    public const string State = "state";
    public const string Enemy = "enemy";
    public const string Class = "class";
    public const string Map = "map";
    public const string Influence = "influence";
    public const string Tier = "tier";
    public const string Received = "received";

    // kinds that need a name after the colon
    public static IReadOnlySet<string> NamedKinds { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        Var, Switch, Actor, Party, Item, Arte, State, Enemy, Class, Influence, Tier
    };

    // kinds written on their own
    public static IReadOnlySet<string> PlainKinds { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        Leader, Money, Currency, Map, Received
    };

    // kinds that can be followed by .property ({actor:Rusk.level}, {item:Potion.count})
    public static IReadOnlySet<string> PropertyKinds { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        Actor, Party, Leader, Item, Received
    };

    // the actor properties every game has; any attribute name (.power) is allowed as well
    public static IReadOnlySet<string> ActorProperties { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "nickname", "level", "class", "life", "maxlife", "mana", "maxmana", "exp"
    };

    public static bool IsKind(string word) => NamedKinds.Contains(word) || PlainKinds.Contains(word);

    public override string ToString() => Raw;
}

/// <summary>
/// An option's condition ({if seen_noise}, {if not seen_noise}, {if var:chapter >= 5}). A bare name is a switch, or a
/// variable when it's compared. Operator and Value are null for an on / off test.
/// </summary>
public sealed record DialogueCondition(bool Negate, DialogueTag Tag, string? Operator, string? Value, string Raw)
{
    public override string ToString() => Raw;
}
