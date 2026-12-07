using GameLibrary.Enumerations;
using GameLibrary.Utilities;

namespace GameLibrary.Models.Conditions;

public partial class VariableCondition : Condition
{
    public string? VariableName
    {
        get;
        set => SetField(ref field, value);
    }

    // equals unless set, so conditions saved before comparisons existed still mean the same
    public Comparison Comparison
    {
        get;
        set => SetField(ref field, value);
    }

    public string? Value
    {
        get;
        set => SetField(ref field, value);
    }

    public override string ToString() => $"Variable: {VariableName} {ValueComparison.Symbol(Comparison)} {Value}";
}
