using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using GameLibrary.Services.Json;

namespace GameLibrary.Models.Actions;

/// <summary>
/// Branches on one variable (DialogueSystem.md section 8.7). The first case holding the variable's value runs;
/// Otherwise runs when no case matched.
/// </summary>
public partial class SwitchAction : PageAction
{
    public string? Variable
    {
        get;
        set => SetField(ref field, value);
    }

    public ObservableCollection<SwitchCase> Cases { get; init; } = [];

    [JsonConverter(typeof(PageActionListConverter))]
    public ObservableCollection<PageAction> OtherwiseActions { get; init; } = [];

    // the Otherwise branch can be left out
    public bool HasOtherwise
    {
        get;
        set => SetField(ref field, value);
    }

    public override string ToString() => $"Switch: {Variable}";
}
