using System.Collections.ObjectModel;
using GameEngine.Pages;
using GameEngine.Scenes;
using GameEngine.Services.Influence;
using GameEngine.Services.Party;
using GameLibrary.Services.GameData;
using MercuryLibrary.WinUI3Components;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;

namespace GameEngine.Interface;

/// <summary>
/// The influence notes (DialogueSystem.md 5): "Rusk approves." or "Rusk disapproves." in the top right corner when a
/// change asks for a note. Each stays a couple of seconds and fades; several at once stack. They never stop the game.
/// The wording is the game's (Relationships settings), with the change's number when Show Numbers is on.
/// </summary>
public partial class InfluenceNotes : ScreenLayer
{
    #region Constants

    private const int ShownMilliseconds = 2600;

    private const int FadeMilliseconds = 400;

    #endregion

    #region Fields

    private readonly IGameDataService _gameDataService;
    private readonly PartyService _partyService;
    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();

    // game loop only: each note showing and its age in updates
    private readonly List<(InfluenceNote Note, int Age)> _notes = [];

    #endregion

    #region Constructors

    public InfluenceNotes(IGameDataService gameDataService, InfluenceService influenceService, PartyService partyService)
    {
        _gameDataService = gameDataService;
        _partyService = partyService;
        influenceService.Changed += OnChanged;
    }

    #endregion

    #region Properties

    public override bool PausesGame => false;

    // what the view shows, changed on the ui thread only
    public ObservableCollection<InfluenceNote> Notes { get; } = [];

    #endregion

    #region Methods

    public override void Update(GameCamera camera)
    {
        if (_notes.Count == 0) return;

        var shown = Math.Max(1, _gameDataService.Updates(ShownMilliseconds));
        var fade = Math.Max(1, _gameDataService.Updates(FadeMilliseconds));
        for (var i = _notes.Count - 1; i >= 0; i--)
        {
            var (note, age) = _notes[i];
            age++;
            if (age >= shown)
            {
                _notes.RemoveAt(i);
                _dispatcher.TryEnqueue(() => Notes.Remove(note));
                continue;
            }

            _notes[i] = (note, age);
            if (age > shown - fade)
            {
                var opacity = (shown - age) / (double) fade;
                _dispatcher.TryEnqueue(() => note.Opacity = opacity);
            }
        }
    }

    #endregion

    #region Private Methods

    private void OnChanged(object? sender, InfluenceChange change)
    {
        if (!change.ShowNote) return;

        var settings = _gameDataService.Relationships;
        var name = _partyService.Actor(change.Actor)?.Name ?? string.Empty;
        var text = (change.Change > 0 ? settings.ApproveText : settings.DisapproveText).Replace("{name}", name);
        if (settings.ShowNumbers) text += $" ({(change.Change > 0 ? "+" : string.Empty)}{change.Change})";

        var approves = change.Change > 0;
        InfluenceNote note = new(text, approves);
        _notes.Add((note, 0));
        _dispatcher.TryEnqueue(() => Notes.Add(note));
    }

    #endregion
}

/// <summary>One note in the corner. Made anywhere, changed on the ui thread.</summary>
public partial class InfluenceNote(string text, bool approves) : PropertyChangedUpdater
{
    public string Text { get; } = text;

    // the shared interface's gold for approval, its red for disapproval; made when the view first reads it, on the ui thread
    public Brush Mark => field ??= new SolidColorBrush(approves
        ? Windows.UI.Color.FromArgb(255, 0xF2, 0xD5, 0x8A)
        : Windows.UI.Color.FromArgb(255, 0xD2, 0x44, 0x3A));

    public string Symbol { get; } = approves ? "▲" : "▼";

    public double Opacity
    {
        get;
        set => SetField(ref field, value);
    } = 1;
}
