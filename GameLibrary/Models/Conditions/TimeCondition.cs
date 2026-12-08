using GameLibrary.Enumerations;

namespace GameLibrary.Models.Conditions;

/// <summary>The time of day the clock is in (Day and Night on the System page). With day and night off it is always Day.</summary>
public partial class TimeCondition : Condition
{
    public DayPhase Phase
    {
        get;
        set => SetField(ref field, value);
    } = DayPhase.Night;

    // untick for "is not"
    public bool Is
    {
        get;
        set => SetField(ref field, value);
    } = true;

    public override string ToString() => Is ? $"Time is {Phase}" : $"Time is not {Phase}";
}
