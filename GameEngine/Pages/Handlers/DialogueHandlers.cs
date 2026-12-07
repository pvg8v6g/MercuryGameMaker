using GameEngine.Interface;
using GameEngine.Services.GameState;
using GameLibrary.Dialogue;
using GameLibrary.Enumerations;
using GameLibrary.Models.Actions;

namespace GameEngine.Pages.Handlers;

/// <summary>
/// Dialogue: plays a block in the dialogue window and holds the page until it's done (the question answered, when it
/// asks one). When another page is talking, this one waits its turn. A Bubble block shows over the speakers' heads
/// instead, holding the page until its last bubble fades, or not at all when it's set not to wait. In a playing skit
/// every block shows in the window with the skit's busts, bubbles included, and a skipped skit shows none of them.
/// </summary>
public class DialogueHandler(DialogueWindow window, DialogueBubbles bubbles, SkitStage skitStage) : ActionHandler<DialogueAction>
{
    protected override ActionResult Start(PageRun run, DialogueAction action)
    {
        if (skitStage.IsSkipping(run))
        {
            window.Skipped(action);
            return ActionResult.Done;
        }

        if (IsBubble(run, action))
        {
            if (!bubbles.Play(run, action)) return ActionResult.Done;
            return action.BubbleWaits ? ActionResult.Busy : ActionResult.Done;
        }

        var state = run.State<DialogueState>();
        state.Waiting = !window.CanPlay(run);
        if (state.Waiting) return ActionResult.Busy;
        return window.Play(run, action) ? ActionResult.Busy : ActionResult.Done;
    }

    // waiting its turn it starts once the window is free, playing it holds the page until the block is done
    protected override ActionResult Update(PageRun run, DialogueAction action)
    {
        if (IsBubble(run, action)) return bubbles.IsPlaying(run, action) ? ActionResult.Busy : ActionResult.Done;

        var state = run.State<DialogueState>();
        if (!state.Waiting) return window.IsPlaying(run) ? ActionResult.Busy : ActionResult.Done;
        if (!window.CanPlay(run)) return ActionResult.Busy;

        state.Waiting = false;
        return window.Play(run, action) ? ActionResult.Busy : ActionResult.Done;
    }

    private bool IsBubble(PageRun run, DialogueAction action) => action.Style == DialogueStyle.Bubble && !skitStage.Owns(run);

    private class DialogueState
    {
        public bool Waiting { get; set; }
    }
}

/// <summary>
/// Switch: runs the first case holding the variable's value, or Otherwise when none does. Numbers match as numbers
/// (5 matches 05), anything else as text ignoring capitals. The case runs as a list of its own and the page carries on
/// after the Switch.
/// </summary>
public class SwitchHandler(IGameStateService gameStateService) : ActionHandler<SwitchAction>
{
    protected override ActionResult Start(PageRun run, SwitchAction action)
    {
        var value = gameStateService.Variables.GetValueOrDefault(action.Variable ?? string.Empty, string.Empty);

        // a case's values may be written together ("1, 3")
        var match = action.Cases.FirstOrDefault(x => x.Values
            .SelectMany(v => v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Any(v => DialogueValues.Same(value, v)));

        var actions = match?.Actions ?? (action.HasOtherwise ? action.OtherwiseActions : null);
        if (actions is { Count: > 0 }) run.Lists.Push(new ActionList(actions));
        return ActionResult.Done;
    }
}
