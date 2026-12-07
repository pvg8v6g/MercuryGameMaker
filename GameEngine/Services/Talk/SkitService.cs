using GameEngine.Interface;
using GameEngine.Pages;
using GameEngine.Services.Dialogue;
using GameEngine.Services.GameState;
using GameEngine.Services.Input;
using GameLibrary.Dialogue;
using GameLibrary.Enumerations;
using GameLibrary.Models;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Conversations;
using GameLibrary.Models.Fighter;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Location;

namespace GameEngine.Services.Talk;

/// <summary>
/// Skits (DialogueSystem.md 11): short party chats on the road. A skit is a conversation of Kind Skit, ready the same
/// way a talk is (not seen, not expired, its conditions, people, place and requirement all pass; skits have no
/// refusals). At a safe moment (the player free on the field, nothing else on screen, no no_talk or no_skit tag here)
/// and once the cooldown since the last skit has run out, the best ready skit is offered: a mandatory one plays by
/// itself after a short beat, an optional one shows the prompt in a corner until the player presses the key or its
/// time runs out. A playing skit stops the field and runs on the skit stage; it's marked seen (and goes in the talk
/// log) when it runs to its end, skipped or not. The cooldown counts only the time the player is free, and is saved.
/// Runs on the game loop.
/// </summary>
public class SkitService(
    IGameDataService gameDataService,
    IGameStateService gameStateService,
    IInputService inputService,
    ILocationService locationService,
    TalkBoardService talkBoardService,
    LocationTagService locationTagService,
    ConversationService conversationService,
    ActionRunner actionRunner,
    DialogueWindow dialogueWindow,
    GameDialogueValues values,
    SkitStage stage,
    SkitPrompt prompt)
{
    #region Constants

    // which skits are ready is worked out twice a second, not every update
    private const int CheckEvery = 30;

    // a mandatory skit waits this long once the moment is safe, so it doesn't cut into the player's last step
    private const int MandatoryBeatMilliseconds = 500;

    #endregion

    #region Fields

    private int _timer = CheckEvery;

    // the optional skit the prompt offers and the seconds it has left, or the mandatory one waiting for its beat
    private Conversation? _offer;
    private double _offerLeft;
    private Conversation? _waiting;
    private int _beat;

    // the skit playing, as a page of the player's
    private PageRun? _run;

    // keys count when they go down; held when a skit starts or ends, they mustn't count again
    private bool _promptWasDown = true;
    private bool _skipWasDown = true;

    #endregion

    #region Properties

    /// <summary>A skit is on the stage: the field stays stopped.</summary>
    public bool IsPlaying => _run is not null;

    #endregion

    #region Methods

    /// <summary>Called once an update while a map is up, paused or not: a playing skit runs on through the pause it makes.</summary>
    public void Update(bool paused)
    {
        var settings = gameDataService.Skits;
        var promptDown = inputService.IsDown(settings.PromptKey);
        var promptPressed = promptDown && !_promptWasDown;
        _promptWasDown = promptDown;
        var skipDown = inputService.IsDown(settings.SkipKey);
        var skipPressed = skipDown && !_skipWasDown;
        _skipWasDown = skipDown;

        if (_run is { } run)
        {
            Play(run, skipPressed);
            return;
        }

        if (!settings.Enabled || !gameDataService.Conversations.Any(x => x.Kind == ConversationKind.Skit))
        {
            Withdraw();
            return;
        }

        // the prompt hides while anything else is going on and comes back afterwards with the time it had left
        if (!IsSafe(paused))
        {
            prompt.Hide();
            _beat = 0;
            return;
        }

        var seconds = gameDataService.FrameRate / 1000.0;
        if (gameStateService.SkitCooldown > 0) gameStateService.SkitCooldown = Math.Max(0, gameStateService.SkitCooldown - seconds);

        if (++_timer >= CheckEvery)
        {
            _timer = 0;
            Choose();
        }

        if (_waiting is { } mandatory)
        {
            if (++_beat >= gameDataService.Updates(MandatoryBeatMilliseconds)) Start(mandatory);
            return;
        }

        if (_offer is not { } offer) return;

        prompt.Show(KeyName(settings.PromptKey), settings.Word, TitleOf(offer), settings.PromptCorner);
        if (promptPressed)
        {
            Start(offer);
            return;
        }

        _offerLeft -= seconds;
        if (_offerLeft > 0) return;

        // gone unplayed: not seen, so it can be offered again at a later chance
        Withdraw();
        gameStateService.SkitCooldown = settings.CooldownSeconds;
    }

    #endregion

    #region Private Methods

    // the player is free on the field: no page holding them, no battle, no window, no change of map, and skits are
    // allowed here
    private bool IsSafe(bool paused) =>
        !paused
        && gameStateService is { Player: not null, ActiveMap: not null, IsPlayerBusy: false, Battle: null, BattleRequest: null, IsFrozen: false, IsTransferring: false }
        && !dialogueWindow.IsShowing
        && !talkBoardService.IsBlocked
        && !locationTagService.IsOn(gameDataService.Skits.NoSkitTag);

    // drops what's offered that stopped being ready, then offers the best ready skit once the cooldown is over. A
    // mandatory skit goes before an optional one, even one already offered
    private void Choose()
    {
        if (_offer is { } offer && !IsReady(offer)) Withdraw();
        if (_waiting is { } waiting && !IsReady(waiting)) _waiting = null;
        if (_waiting is not null || gameStateService.SkitCooldown > 0) return;

        var best = gameDataService.Conversations
            .Where(x => x.Kind == ConversationKind.Skit && (x.Mandatory || _offer is null) && IsReady(x))
            .OrderByDescending(x => x.Mandatory)
            .ThenByDescending(x => x.Priority)
            .ThenBy(x => x.Id)
            .FirstOrDefault();
        if (best is null) return;

        if (best.Mandatory)
        {
            Withdraw();
            _waiting = best;
            _beat = 0;
            return;
        }

        _offer = best;
        _offerLeft = best.Waits > 0 ? best.Waits : gameDataService.Skits.PromptSeconds;
    }

    private bool IsReady(Conversation skit) => talkBoardService.State(skit) == TalkState.Ready;

    private void Withdraw()
    {
        _offer = null;
        prompt.Hide();
    }

    // the skit runs as a page of the player's, on the stage
    private void Start(Conversation skit)
    {
        Withdraw();
        _waiting = null;
        _beat = 0;
        if (gameStateService.Player is not { } player) return;

        var seenBefore = gameStateService.SeenConversations.Contains(skit.Key.Trim());
        var run = new PageRun(player, new Page { PageTrigger = PageTrigger.Action });
        conversationService.Play(run, skit);

        var settings = gameDataService.Skits;
        stage.Open(run, settings.Word, TitleOf(skit), Members(skit), settings.AllowSkip || seenBefore);
        _run = run;
        _skipWasDown = true;
        gameStateService.IsPlayerBusy = true;
    }

    // its actions run once the stage has faded in; when they're done the stage fades out, and then the cooldown starts
    private void Play(PageRun run, bool skipPressed)
    {
        gameStateService.IsPlayerBusy = true;
        if (stage.IsDone)
        {
            _run = null;
            _promptWasDown = true;
            gameStateService.SkitCooldown = gameDataService.Skits.CooldownSeconds;
            return;
        }

        if (!stage.IsReady) return;

        // skipping ends the lines at once; a question being answered finishes first
        if (skipPressed && stage.CanSkip && !stage.IsSkipping(run) && !dialogueWindow.IsAsking)
        {
            stage.Skip();
            dialogueWindow.Stop();
        }

        actionRunner.Update(run);
        if (run.IsFinished) stage.End();
    }

    // who stands on the stage, left to right: by default in the order they first speak, then anyone else in the skit
    // who doesn't speak; with Fixed Order, the owner and Participants as listed, then anyone else who speaks
    private List<(Guid Actor, DialogueBust? Bust)> Members(Conversation skit)
    {
        var speakers = PageActions.All(skit.Actions)
            .OfType<DialogueAction>()
            .SelectMany(x => DialogueParser.Parse(x.Script).Boxes)
            .Select(x => x.Speaker)
            .OfType<DialogueSpeaker>()
            .Select(values.Speaker)
            .OfType<Fighter>()
            .Select(x => x.Guid);
        IEnumerable<Guid> listed = skit.Owner is { } owner ? [owner, .. skit.Participants] : skit.Participants;

        var order = (skit.FixedOrder ? listed.Concat(speakers) : speakers.Concat(listed)).Distinct();
        List<(Guid, DialogueBust?)> members = [];
        foreach (var guid in order)
        {
            if (gameDataService.Actors.FirstOrDefault(x => x.Guid == guid) is not { } actor) continue;
            members.Add((guid, DialogueBust.For(new DialogueSpeaker(actor.Name), actor, locationService.GameDirectory, null, null)));
        }

        return members;
    }

    private static string TitleOf(Conversation skit) =>
        !string.IsNullOrWhiteSpace(skit.PromptTitle) ? skit.PromptTitle.Trim()
        : !string.IsNullOrWhiteSpace(skit.Title) ? skit.Title.Trim()
        : skit.Key;

    // Number5 shows as 5, the rest by name
    private static string KeyName(Windows.System.VirtualKey key) =>
        key is >= Windows.System.VirtualKey.Number0 and <= Windows.System.VirtualKey.Number9 ? ((int) (key - Windows.System.VirtualKey.Number0)).ToString() : key.ToString();

    #endregion
}
