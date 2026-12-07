using GameLibrary.Enumerations;
using GameLibrary.Utilities;

namespace GameLibrary.Models.Conditions;

/// <summary>An actor's influence compared with a value (DialogueSystem.md 3.3), such as Rusk &gt;= 40.</summary>
public partial class InfluenceCondition : Condition
{
    public Guid? ActorId
    {
        get;
        set => SetField(ref field, value);
    }

    public string? ActorName
    {
        get;
        set => SetField(ref field, value);
    }

    public Comparison Comparison
    {
        get;
        set => SetField(ref field, value);
    } = Comparison.GreaterThanOrEquals;

    public int Value
    {
        get;
        set => SetField(ref field, value);
    }

    public override string ToString() => $"Influence: {ActorName} {ValueComparison.Symbol(Comparison)} {Value}";
}
