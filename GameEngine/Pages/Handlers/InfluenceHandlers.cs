using GameEngine.Services.Influence;
using GameLibrary.Models.Actions;

namespace GameEngine.Pages.Handlers;

/// <summary>Change Influence: moves the actor's influence by the amount, with the note in the corner when it's on.</summary>
public class ChangeInfluenceHandler(InfluenceService influenceService) : ActionHandler<ChangeInfluenceAction>
{
    protected override ActionResult Start(PageRun run, ChangeInfluenceAction action)
    {
        influenceService.Change(action.ActorId, action.Amount, action.ShowNote);
        return ActionResult.Done;
    }
}

/// <summary>Set Influence: puts the actor's influence at a value, or at least or at most a value. No note.</summary>
public class SetInfluenceHandler(InfluenceService influenceService) : ActionHandler<SetInfluenceAction>
{
    protected override ActionResult Start(PageRun run, SetInfluenceAction action)
    {
        influenceService.Set(action.ActorId, action.Mode, action.Value);
        return ActionResult.Done;
    }
}
