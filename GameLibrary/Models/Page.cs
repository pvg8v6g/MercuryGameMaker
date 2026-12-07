using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using GameLibrary.Enumerations;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Conditions;
using GameLibrary.Models.Modules;
using GameLibrary.Services.Json;

namespace GameLibrary.Models;

public partial class Page : BaseModel
{
    #region Properties

    public Guid EntityId
    {
        get;
        set => SetField(ref field, value);
    }

    public PageTrigger PageTrigger
    {
        get;
        set => SetField(ref field, value);
    } = PageTrigger.Action;

    [JsonConverter(typeof(PageActionListConverter))]
    public ObservableCollection<PageAction> Actions { get; init; } = [];

    public ObservableCollection<Module> Modules { get; init; } = [];

    public ObservableCollection<Condition> Conditions { get; init; } = [];

    // leaving the map and coming back finds the entity where it was (and facing the same way), off: back where it was placed
    public bool RemembersPosition
    {
        get;
        set => SetField(ref field, value);
    } = true;

    // an animation (Animations page) that plays on the entity over and over for as long as this page is active, such
    // as a sparkle on a crystal. None plays nothing
    public Guid? LoopingAnimationId
    {
        get;
        set => SetField(ref field, value);
    }

    #endregion
}
