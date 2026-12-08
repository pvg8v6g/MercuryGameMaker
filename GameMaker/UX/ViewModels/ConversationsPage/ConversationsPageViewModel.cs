using System.Collections.ObjectModel;
using System.ComponentModel;
using GameLibrary.Commands;
using GameLibrary.Dialogue.Scripts;
using GameLibrary.Enumerations;
using GameLibrary.Models.Conversations;
using GameLibrary.Models.Fighter;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Services.Json;
using GameLibrary.Services.Location;
using GameLibrary.Utilities.Calculations;
using GameMaker.Services.Navigation;
using GameMaker.UX.Models.Choices;
using GameMaker.UX.ViewModels.ActionLists;
using GameMaker.UX.ViewModels.Fields;
using GameMaker.UX.ViewModels.Popups.ConversationPreview;
using GameMaker.UX.ViewModels.Popups.DialogueEditor;
using GameMaker.UX.ViewModels.Popups.ScriptImport;
using Microsoft.UI.Xaml.Controls;
using GameMaker.UX.ViewModels.Rows;

namespace GameMaker.UX.ViewModels.ConversationsPage;

/// <summary>
/// The Conversations page (DialogueSystem.md section 7): every talk in the game, filtered on the left by who owns it,
/// its kind and a search. The picked talk shows as a card saying what it does in plain words (with anything that would
/// stop it working, and what plays it), then when it's offered, the skit settings for a skit, the talk itself, and the
/// rarer rules (expiry, the influence gate and its refusal) folded away until they're wanted. The action and condition
/// lists are the same editors a map page uses.
/// </summary>
public class ConversationsPageViewModel : BaseViewModel<Conversation>
{
    #region Fields

    private static readonly SectionItem[] CommonSections =
    [
        new("The talk", "\uE8BD"),
        new("When it's ready", "\uE823"),
        new("Expiry & refusal", "\uE72E")
    ];

    private static readonly SectionItem SkitSection = new("Skit", "\uE8F2");

    private const string Everyone = "Everyone";
    private const string NoOwner = "No owner (scenes)";
    private const string AllKinds = "All kinds";

    private readonly IGameDataService _gameDataService;
    private readonly IGraphicsService _graphicsService;
    private readonly ILocationService _locationService;
    private readonly INavigationService _navigationService;

    // the talk the cards are watching, to describe it again as it's edited
    private Conversation? _watched;

    #endregion

    #region Construction

    public ConversationsPageViewModel(
        IGameDataService gameDataService,
        IJsonService jsonService,
        IGraphicsService graphicsService,
        ILocationService locationService,
        INavigationService navigationService) : base(jsonService)
    {
        _gameDataService = gameDataService;
        _graphicsService = graphicsService;
        _locationService = locationService;
        _navigationService = navigationService;

        // a conversation has no entity of its own, so it can't check a self switch or show a page's face
        Conditions = new ConditionListEditor(gameDataService, navigationService, false);
        Expiry = new ConditionListEditor(gameDataService, navigationService, false);
        Requirement = new ConditionListEditor(gameDataService, navigationService, false);
        Talk = new ActionListEditor(gameDataService, graphicsService, locationService, navigationService, null);
        Refusal = new ActionListEditor(gameDataService, graphicsService, locationService, navigationService, null);

        Conditions.Changed += RefreshInsights;
        Expiry.Changed += RefreshInsights;
        Requirement.Changed += RefreshInsights;
        Talk.Changed += RefreshInsights;
        Refusal.Changed += RefreshInsights;

        Participants = new RecordRows<Conversation, ToggleRow<Conversation>>(gameDataService.Actors, x => new ToggleRow<Conversation>(x, c => c.Participants));
    }

    #endregion

    #region Properties

    public IGameDataService GameDataService => _gameDataService;

    // the talks the filters let through, in the order the list shows them
    public ObservableCollection<Conversation> Visible { get; } = [];

    public ConversationKind[] Kinds { get; } = Enum.GetValues<ConversationKind>();

    public LocationRuleMode[] WhereModes { get; } = Enum.GetValues<LocationRuleMode>();

    public ConditionListEditor Conditions { get; }

    public ConditionListEditor Expiry { get; }

    public ConditionListEditor Requirement { get; }

    public ActionListEditor Talk { get; }

    public ActionListEditor Refusal { get; }

    // everyone who must be in the active party for the talk, a tick per actor
    public RecordRows<Conversation, ToggleRow<Conversation>> Participants { get; }

    public bool HasNoConversations => _gameDataService.Conversations.Count == 0;

    public bool HasNoMatches => !HasNoConversations && Visible.Count == 0;

    protected override ObservableCollection<Conversation> EntityCollection => Visible;

    #endregion

    #region Filters

    public string SearchText
    {
        get;
        set
        {
            if (SetField(ref field, value ?? string.Empty)) Refilter();
        }
    } = string.Empty;

    // Everyone, No owner, then each actor
    public ObservableCollection<NamedChoice> OwnerFilters { get; } = [];

    public NamedChoice? OwnerFilter
    {
        get;
        set
        {
            // the dropdown clears its pick when its list is rebuilt, that never changes the filter
            if (value is null || !SetField(ref field, value)) return;
            Refilter();
        }
    }

    public string[] KindFilters { get; } = [AllKinds, .. Enum.GetNames<ConversationKind>()];

    public string KindFilter
    {
        get;
        set
        {
            if (value is null || !SetField(ref field, value)) return;
            Refilter();
        }
    } = AllKinds;

    #endregion

    #region Picked talk

    // the owner dropdown: none (a scene) first, then each actor
    public NamedChoice[] OwnerChoices
    {
        get;
        private set => SetField(ref field, value);
    } = [];

    public NamedChoice? Owner
    {
        get => SelectedEntity is { } talk ? NamedChoice.Find(OwnerChoices, talk.Owner) : null;
        set
        {
            if (value is null || SelectedEntity is not { } talk || talk.Owner == value.Id) return;

            talk.Owner = value.Id;
            OnPropertyChanged();
            RefreshInsights();
        }
    }

    public ConversationKind Kind
    {
        get => SelectedEntity?.Kind ?? ConversationKind.Story;
        set
        {
            if (SelectedEntity is not { } talk || talk.Kind == value) return;

            talk.Kind = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsSkit));
            RefreshSections();
            RefreshInsights();
        }
    }

    public bool IsSkit => SelectedEntity?.Kind == ConversationKind.Skit;

    // the tabs under the card; the Skit tab is only there for a skit
    public ObservableCollection<SectionItem> Sections { get; } = [.. CommonSections];

    public int SectionIndex
    {
        get;
        set
        {
            // switching tabs passes through "nothing picked" (-1), which is ignored so a tab always shows
            if (value < 0) return;

            SetField(ref field, value);
            OnPropertyChanged(nameof(ShowsTalk));
            OnPropertyChanged(nameof(ShowsReady));
            OnPropertyChanged(nameof(ShowsRules));
            OnPropertyChanged(nameof(ShowsSkit));
        }
    }

    public bool ShowsTalk => SectionIndex == 0;

    public bool ShowsReady => SectionIndex == 1;

    public bool ShowsRules => SectionIndex == 2;

    public bool ShowsSkit => SectionIndex == 3 && IsSkit;

    public LocationRuleMode WhereMode
    {
        get => SelectedEntity?.Where.Mode ?? LocationRuleMode.Anywhere;
        set
        {
            if (SelectedEntity is not { } talk || talk.Where.Mode == value) return;

            talk.Where.Mode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasWhereTags));
            RefreshInsights();
        }
    }

    public bool HasWhereTags => WhereMode != LocationRuleMode.Anywhere;

    public string Summary
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    public IReadOnlyList<string> Problems
    {
        get;
        private set => SetField(ref field, value);
    } = [];

    public bool HasProblems
    {
        get;
        private set => SetField(ref field, value);
    }

    public string UsedBy
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    #endregion

    #region Commands

    // plays the picked talk in the game's dialogue box, with test values standing in for the game
    public AsyncRelayCommand PreviewCommand => field ??= new AsyncRelayCommand(ShowPreview);

    // reads a talk script (.md) into the game: new talks come in, ones the game has are replaced only when ticked
    public AsyncRelayCommand ImportScriptCommand => field ??= new AsyncRelayCommand(ImportScript);

    // writes the talks the list is showing out as a talk script, to rewrite and import again
    public AsyncRelayCommand ExportScriptCommand => field ??= new AsyncRelayCommand(ExportScript);

    #endregion

    #region Actions

    // talks, actors and maps may have changed on other pages (or a game was loaded) since the page was last shown
    protected override Task LoadedAction()
    {
        RebuildOwners();
        Refilter();
        RefreshUsedBy();
        return Task.CompletedTask;
    }

    protected override Task OnSelectedIndexChanged(int index)
    {
        var talk = SelectedEntity;
        Watch(talk);

        Conditions.Conditions = talk?.Conditions;
        Expiry.Conditions = talk?.ExpiryConditions;
        Requirement.Conditions = talk?.Requirement;
        Talk.Actions = talk?.Actions;
        Refusal.Actions = talk?.RefuseActions;
        Participants.Bind(talk);

        OnPropertyChanged(nameof(Owner));
        OnPropertyChanged(nameof(Kind));
        OnPropertyChanged(nameof(IsSkit));
        RefreshSections();
        OnPropertyChanged(nameof(WhereMode));
        OnPropertyChanged(nameof(HasWhereTags));
        RefreshInsights();
        RefreshUsedBy();
        return Task.CompletedTask;
    }

    // a new talk starts out belonging to the owner and kind the list is showing, so it doesn't vanish from the list
    protected override void NewEntity(string? newEntityName = null)
    {
        var talk = new Conversation
        {
            Id = NextId(),
            Key = UniqueKey("new_talk"),
            Title = "New Conversation",
            Owner = OwnerFilter?.Id,
            Kind = Enum.TryParse<ConversationKind>(KindFilter, out var kind) ? kind : ConversationKind.Story
        };
        talk.Name = talk.Key;
        if (talk.Owner is { } owner) talk.Participants.Add(owner);

        Add(talk);
    }

    protected override void PasteEntity()
    {
        if (CopiedModel is null || JsonService.Clone(CopiedModel) is not { } clone) return;

        clone.Guid = Guid.NewGuid();
        clone.Id = NextId();
        clone.Key = UniqueKey($"{CopiedModel.Key}_copy");
        clone.Name = clone.Key;
        Add(clone);
    }

    protected override void DeleteEntity()
    {
        if (SelectedEntity is not { } talk) return;

        _gameDataService.Conversations.Remove(talk);
        base.DeleteEntity();
        OnPropertyChanged(nameof(HasNoConversations));
    }

    #endregion

    #region Private Methods

    private async Task ShowPreview()
    {
        if (SelectedEntity is not { } talk) return;

        await _navigationService.ShowConversationPreviewPopup(new ConversationPreviewViewModel(talk, _gameDataService, _graphicsService, _locationService));
    }

    private async Task ImportScript()
    {
        if (await _navigationService.PickFile(".md") is not { } path) return;

        var context = ScriptContext();
        var fileName = Path.GetFileName(path);
        var result = new ScriptImporter(context).Import(await File.ReadAllTextAsync(path), fileName);
        var popup = new ScriptImportViewModel(result, fileName, _gameDataService.Conversations, context);
        if (await _navigationService.ShowScriptImportPopup(popup) != ContentDialogResult.Primary) return;

        // a replaced talk keeps its place, Guid and Id, so its file and anything pointing at it stay the same
        Conversation? first = null;
        foreach (var row in popup.Chosen.ToList())
        {
            var talk = row.Talk;
            if (row.Existing is { } old && _gameDataService.Conversations.IndexOf(old) is var index and >= 0)
            {
                talk.Guid = old.Guid;
                talk.Id = old.Id;
                _gameDataService.Conversations[index] = talk;
            }
            else
            {
                talk.Id = NextId();
                _gameDataService.Conversations.Add(talk);
            }
            first ??= talk;
        }
        if (first is null) return;

        // the filters are cleared when they'd hide what came in, and the first talk is picked
        if (!Matches(first))
        {
            SearchText = string.Empty;
            OwnerFilter = OwnerFilters.FirstOrDefault();
            KindFilter = AllKinds;
        }
        Refilter();
        SelectedIndex = Visible.IndexOf(first);
        RefreshUsedBy();
    }

    private async Task ExportScript()
    {
        if (Visible.Count == 0) return;

        var name = OwnerFilter is { Name: not Everyone and not NoOwner } owner ? owner.Name : KindFilter == nameof(ConversationKind.Skit) ? "Skits" : "Talks";
        if (await _navigationService.PickSaveFile(name, "Talk script", ".md") is not { } path) return;

        var exporter = new ScriptExporter(ScriptContext());
        await File.WriteAllTextAsync(path, exporter.Export([.. Visible]));
        if (exporter.Problems.Count == 0) return;

        var shown = exporter.Problems.Take(15).ToList();
        if (exporter.Problems.Count > shown.Count) shown.Add($"…and {exporter.Problems.Count - shown.Count} more.");
        await _navigationService.ShowMessage("Some things stay in the editor",
            "The script is saved, but these can't be written in a script. They're marked with a > note, and importing the script again over these talks would lose them:\n\n" + string.Join("\n", shown));
    }

    // what scripts are read and written against: the actors, their tiers, the talks, and the Dialogue editor's test
    // values for checking faces and speakers
    private ScriptContext ScriptContext() => new(
        _gameDataService.Actors,
        _gameDataService.Relationships,
        _gameDataService.Conversations,
        new EditorDialogueValues(_gameDataService, DialogueTestValues.Session));

    // the Skit tab comes and goes with the kind; a talk that stops being a skit leaves its tab for the first one
    private void RefreshSections()
    {
        var hasSkit = Sections.Contains(SkitSection);
        if (IsSkit && !hasSkit) Sections.Add(SkitSection);
        else if (!IsSkit && hasSkit) Sections.Remove(SkitSection);

        if (SectionIndex >= Sections.Count) SectionIndex = 0;
        OnPropertyChanged(nameof(ShowsSkit));
    }

    private void Add(Conversation talk)
    {
        _gameDataService.Conversations.Add(talk);

        // a search that would hide it is cleared, so the new talk is always on screen
        if (!Matches(talk)) SearchText = string.Empty;
        Refilter();
        SelectedIndex = Visible.IndexOf(talk);
        OnPropertyChanged(nameof(HasNoConversations));
    }

    private int NextId() => Calculations.GetNextId([.. _gameDataService.Conversations.Select(x => x.Id)]);

    private string UniqueKey(string start)
    {
        var keys = _gameDataService.Conversations.Select(x => x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!keys.Contains(start)) return start;

        var number = 2;
        while (keys.Contains($"{start}_{number}")) number++;
        return $"{start}_{number}";
    }

    private void RebuildOwners()
    {
        var actors = _gameDataService.Actors.OrderBy(x => x.Id).ToList();
        OwnerChoices = NamedChoice.List("No one (a scene)", actors);

        var picked = OwnerFilter;
        OwnerFilters.Clear();
        OwnerFilters.Add(new NamedChoice(Guid.Empty, Everyone));
        OwnerFilters.Add(new NamedChoice(null, NoOwner));
        foreach (Fighter actor in actors) OwnerFilters.Add(new NamedChoice(actor.Guid, actor.Name));

        OwnerFilter = OwnerFilters.FirstOrDefault(x => x == picked) ?? OwnerFilters[0];
        OnPropertyChanged(nameof(Owner));
    }

    // the list again from the filters, keeping the picked talk picked when it still shows. Grouped by owner (scenes
    // last), then in the order they were made
    private void Refilter()
    {
        var picked = SelectedEntity;
        var actorOrder = _gameDataService.Actors.Select((x, i) => (x.Guid, i)).ToDictionary(x => x.Guid, x => x.i);

        Visible.Clear();
        foreach (var talk in _gameDataService.Conversations
                     .Where(Matches)
                     .OrderBy(x => x.Owner is { } owner && actorOrder.TryGetValue(owner, out var order) ? order : int.MaxValue)
                     .ThenBy(x => x.Id))
        {
            Visible.Add(talk);
        }

        var index = picked is null ? -1 : Visible.IndexOf(picked);
        if (SelectedIndex == index) _ = OnSelectedIndexChanged(index);
        else SelectedIndex = index;

        OnPropertyChanged(nameof(HasNoMatches));
        OnPropertyChanged(nameof(HasNoConversations));
    }

    private bool Matches(Conversation talk)
    {
        if (OwnerFilter is { Name: not Everyone } owner && talk.Owner != owner.Id) return false;
        if (KindFilter != AllKinds && talk.Kind.ToString() != KindFilter) return false;
        if (SearchText.Trim() is not { Length: > 0 } search) return true;

        return talk.Key.Contains(search, StringComparison.OrdinalIgnoreCase) ||
               talk.Title.Contains(search, StringComparison.OrdinalIgnoreCase);
    }

    private void Watch(Conversation? talk)
    {
        if (_watched is not null)
        {
            _watched.PropertyChanged -= OnTalkChanged;
            _watched.Where.PropertyChanged -= OnTalkChanged;
            _watched.Participants.CollectionChanged -= OnParticipantsChanged;
        }

        _watched = talk;
        if (talk is null) return;

        talk.PropertyChanged += OnTalkChanged;
        talk.Where.PropertyChanged += OnTalkChanged;
        talk.Participants.CollectionChanged += OnParticipantsChanged;
    }

    private void OnTalkChanged(object? sender, PropertyChangedEventArgs e)
    {
        // the list shows the key, which scripts and conditions use, so the record's name follows it
        if (sender is Conversation talk && e.PropertyName == nameof(Conversation.Key)) talk.Name = talk.Key;

        RefreshInsights();
        if (e.PropertyName == nameof(Conversation.Key)) RefreshUsedBy();
    }

    private void OnParticipantsChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) => RefreshInsights();

    private void RefreshInsights()
    {
        if (SelectedEntity is not { } talk)
        {
            Summary = string.Empty;
            Problems = [];
            HasProblems = false;
            return;
        }

        Summary = ConversationInsights.Describe(talk, _gameDataService);
        Problems = ConversationInsights.Problems(talk, _gameDataService);
        HasProblems = Problems.Count > 0;
    }

    // what plays it only changes on other pages (or when its key changes), so it's read when it's picked or shown
    private void RefreshUsedBy()
    {
        UsedBy = SelectedEntity is { } talk ? ConversationInsights.UsedBy(talk, _gameDataService) : string.Empty;
    }

    #endregion
}
