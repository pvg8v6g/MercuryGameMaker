using System.Globalization;
using GameLibrary.Enumerations;

namespace GameLibrary.Utilities;

/// <summary>
/// Compares a variable's value with another (DialogueSystem.md 3.3). Variables are kept as text, so when both sides
/// read as numbers they're compared as numbers (5 is less than 12, and equals 05); otherwise as text, ignoring capitals
/// and the spaces around them. A variable that was never set is empty, which isn't a number.
/// </summary>
public static class ValueComparison
{
    public static bool Compare(string? value, Comparison comparison, string? target)
    {
        value = value?.Trim() ?? string.Empty;
        target = target?.Trim() ?? string.Empty;

        var order = TryNumber(value, out var a) && TryNumber(target, out var b)
            ? a.CompareTo(b)
            : string.Compare(value, target, StringComparison.OrdinalIgnoreCase);

        return comparison switch
        {
            Comparison.NotEquals => order != 0,
            Comparison.GreaterThan => order > 0,
            Comparison.GreaterThanOrEquals => order >= 0,
            Comparison.LessThan => order < 0,
            Comparison.LessThanOrEquals => order <= 0,
            _ => order == 0
        };
    }

    /// <summary>The comparison as it's written: =, !=, &gt;, &gt;=, &lt;, &lt;=.</summary>
    public static string Symbol(Comparison comparison) => comparison switch
    {
        Comparison.NotEquals => "!=",
        Comparison.GreaterThan => ">",
        Comparison.GreaterThanOrEquals => ">=",
        Comparison.LessThan => "<",
        Comparison.LessThanOrEquals => "<=",
        _ => "=="
    };

    private static bool TryNumber(string text, out double number) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
}
