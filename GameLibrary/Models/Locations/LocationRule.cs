using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using GameLibrary.Enumerations;
using MercuryLibrary.WinUI3Components;

namespace GameLibrary.Models.Locations;

/// <summary>
/// Where a conversation can happen (DialogueSystem.md 3.4): anywhere (the default), only where one of the tags is on, or
/// never where any of them is. The tags on now are the map's, those of any area the player stands in, and any a page
/// added with Location Tag.
/// </summary>
public partial class LocationRule : PropertyChangedUpdater
{
    #region Properties

    public LocationRuleMode Mode
    {
        get;
        set => SetField(ref field, value);
    }

    public ObservableCollection<string> Tags { get; init; } = [];

    // the editor's one line of tags
    [JsonIgnore]
    public string TagsText
    {
        get => LocationTags.Join(Tags);
        set
        {
            LocationTags.Set(Tags, value);
            OnPropertyChanged();
        }
    }

    #endregion

    #region Methods

    /// <summary>Whether the rule lets a talk happen where these tags are on.</summary>
    public bool Allows(IReadOnlySet<string> current) => Mode switch
    {
        LocationRuleMode.OnlyAt => Tags.Any(current.Contains),
        LocationRuleMode.NeverAt => !Tags.Any(current.Contains),
        _ => true
    };

    #endregion

    #region Overrides

    public override string ToString() => Mode switch
    {
        LocationRuleMode.OnlyAt => $"only at {TagsText}",
        LocationRuleMode.NeverAt => $"never at {TagsText}",
        _ => "anywhere"
    };

    #endregion
}
