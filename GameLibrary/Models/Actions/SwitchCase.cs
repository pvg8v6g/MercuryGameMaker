using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using GameLibrary.Services.Json;
using MercuryLibrary.WinUI3Components;

namespace GameLibrary.Models.Actions;

/// <summary>One case of a Switch: the values it matches and the actions it runs.</summary>
public partial class SwitchCase : PropertyChangedUpdater
{
    // one or more values ("1" or "1, 3"); numbers match as numbers, anything else as text ignoring capitals
    public ObservableCollection<string> Values { get; init; } = [];

    // shown beside the case in the page list, such as the choice option's text
    public string? Label
    {
        get;
        set => SetField(ref field, value);
    }

    [JsonConverter(typeof(PageActionListConverter))]
    public ObservableCollection<PageAction> Actions { get; init; } = [];

    public override string ToString() => Label is { Length: > 0 } ? $"Case {string.Join(", ", Values)} · {Label}" : $"Case {string.Join(", ", Values)}";
}
