using GameLibrary.Enumerations;
using GameLibrary.Utilities;

namespace GameLibrary.Models.Conditions;

/// <summary>
/// An actor's influence tier compared with a tier (DialogueSystem.md 3.3), such as Rusk at Blood Brothers or above. The
/// tier is kept by its number, counting from 1 at the bottom, so it still means the same while another set of tier
/// names is in use. TierName is only for showing.
/// </summary>
public partial class TierCondition : Condition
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

    public int Tier
    {
        get;
        set => SetField(ref field, value);
    } = 1;

    public string? TierName
    {
        get;
        set => SetField(ref field, value);
    }

    public override string ToString() => $"Tier: {ActorName} {ValueComparison.Symbol(Comparison)} {TierName ?? $"tier {Tier}"}";
}
