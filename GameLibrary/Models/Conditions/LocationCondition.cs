namespace GameLibrary.Models.Conditions;

/// <summary>
/// Whether a location tag is on where the player is (DialogueSystem.md 3.3): on the map, on an area the player stands
/// in, or added by a Location Tag action. Is off means "not here".
/// </summary>
public partial class LocationCondition : Condition
{
    public string? Tag
    {
        get;
        set => SetField(ref field, value);
    }

    public bool Is
    {
        get;
        set => SetField(ref field, value);
    } = true;

    public override string ToString() => $"Location {(Is ? "is" : "is not")}: {Tag}";
}
