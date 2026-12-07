using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using GameLibrary.Models.Conditions;
using GameLibrary.Services.Json;
using MercuryLibrary.WinUI3Components;

namespace GameLibrary.Models.Actions;

/// <summary>One line of a Random Line: the condition it needs to be picked (none: always) and the actions it runs.</summary>
public partial class RandomLine : PropertyChangedUpdater
{
    public Condition? Condition
    {
        get;
        set => SetField(ref field, value);
    }

    [JsonConverter(typeof(PageActionListConverter))]
    public ObservableCollection<PageAction> Actions { get; init; } = [];

    // the page list shows the line with its number, which the Random Line sets as it lists them
    public string Describe(int number) => Condition is null ? $"Line {number}" : $"Line {number} · when {Condition}";
}
