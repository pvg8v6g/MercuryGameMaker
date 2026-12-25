# Dialogue System: Engine Design

Party conversations, influence and the talk board for Mercury Game Maker.

This is an engine feature, so nothing in it is specific to one game. Tale of Betrayal is the first game to use it,
and its settings and scripts live in the game folder:
- `C:\Users\philb\Documents\Tale Of Betrayal 1\Dialogue\PartyTalk.md` (the game's rules and numbers)
- `C:\Users\philb\Documents\Tale Of Betrayal 1\Dialogue\Rusk.md` (the first script, used as the test case)

Status: step 0, the text system (section 8), is built (2026-12-04), speech bubbles included. Steps 1 to 4
(conversation data, Play Conversation, seen tracking, variable comparisons, influence with its Relationships page,
location tags and the talk board with its menu, balloons and refusals) are built (2026-12-04), and so is step 5, skits
(section 11, 2026-12-04). Random Line, the If action's Location condition and the Talk Check panel were added on
2026-12-05. Step 6 is built (2026-12-06): the Relationships page (influence, the talk board and the skit settings),
the Conversations page with its owner, kind and search filters, the plain-language card, when it's ready, the skit
fields, the talk and the folded-away expiry, requirement and refusal, and its Preview. Step 7 is built (2026-12-06):
Import Script and Export Script on the Conversations page (section 7, Script import). The text system was redesigned from
the ground up on 2026-12-03 and replaces the RPG Maker style Show Text, Show Choices, Input Number and Select Item
actions.

**Test NPC:** "Rusk (dialogue test)" on map 40 (Homestead 1) opens a menu with a test for each part of section 8:
the crab talk with its Switch, faces and sides, styling and pacing, printed values, the Number, Text and Item
questions, positions and backgrounds, speech bubbles, and hidden and greyed options. Its last option, "The talk
board", tests step 4: join the party, talk through a Talk action, rest, set Rusk's influence (15, 25, 35, 45, or 0 to
burn the bridge) and turn no_talk on and off. "Rusk (talk board)" beside him has a page that only talks, so he shows the
talk balloon while Rusk has something new; T opens the talk menu. Rusk's quest talks (`rusk_05_pits`,
`rusk_13_champion`, `rusk_14_clear_it`, priority 5, without their chapter and place gates) and idle talks (`rusk_idle`,
`rusk_idle_burned`) are in the game folder's `Conversations`.

**Test skits (step 5):** once Rusk has joined the party, `test_skit_boots` ("Wet Boots", optional, with a choice in it)
is offered in the bottom right corner; Q plays it. After it's been seen and the cooldown has passed (15 seconds in the
test game's `Settings\Skits.data`), `test_skit_supper` ("Before Dark", mandatory, needs the first one seen) plays by
itself. Both go into the talk log when they finish.

---

## 1. Goals

1. **Talks can happen anywhere.** A talk can also be limited to particular places, such as camp, when the story
   needs it.
2. **Everything is optional.** A game that wants plain NPC text uses none of this. Influence is a separate module a
   game can switch off, and so are the notes, tiers and talk board.
3. **Reuse what the engine already has.** A conversation is made of the same `PageAction`s and `Condition`s as a map
   event, so a talk can do anything an event can (give items, start battles, set switches) and the editor reuses
   the same action and condition editors.
4. **Scale to hundreds of talks.** Talks live in their own database, not on map events.
5. **Two ways to write.** The editor, for building and tweaking, and script import, for writing big batches in plain
   text. After import, the editor's data is the source of truth.

## 2. The pieces

```
GameLibrary (data, shared by editor and engine)
  Conversation              a talk: settings + a list of PageActions
  RelationshipSettings      optional: who has influence, ranges, tiers
  new Conditions            Influence, Tier, Seen, Location, Chapter-style comparisons
  new PageActions           Dialogue, Switch, Change Influence, Play Conversation, Set Seen
  DialogueParser            reads a Dialogue block's markdown (section 8), shared so the editor previews exactly
                            what the game shows

GameEngine (runtime)
  ActionRunner              runs any PageAction list one step at a time (shared with map events)
  ConversationService       plays one conversation
  InfluenceService          reads and changes influence, fires notes
  TalkBoardService          decides what each character has ready to say right now
  SkitService               offers an optional skit in the corner, or plays a mandatory one (section 11)
  UI                        dialogue window, ask panels, backlog, influence note, talk menu, camp balloons

GameMaker (editor)
  Conversations page        list + node tree editor
  Relationships page        influence setup per actor
  Dialogue editor           markdown on the left, the real dialogue window as a live preview on the right
  Script import             reads .md talk scripts into Conversations
```

**Prerequisite:** the `ActionRunner` (section 5) now exists and runs map event pages. The dialogue system is built on
it.

---

## 3. Data (GameLibrary)

All data is JSON, one `.data` file per record, the same as Items and Fighters.

| Data | Game folder path |
|---|---|
| Conversations | `Conversations\<guid>.data` |
| Relationship settings | `Settings\Relationships.data` |
| Location tags | on each map (`GameMap`) and map area (`MapArea`) |

### 3.1 Conversation

`Conversation : BaseModel` (so it has Guid, Id, Name, Icon). Everything below is built (steps 1 and 4), and the skit
fields from 11.1 (step 5). Conversations are edited on the Conversations page (step 6, built 2026-12-06); the Rusk
test's are in the game folder's `Conversations` folder.

| Property | Type | Meaning |
|---|---|---|
| `Key` | string | Unique readable id from the script, e.g. `rusk_05_pits`. Used by scripts, flags and Play Conversation. |
| `Title` | string | Shown in the talk log. |
| `Kind` | `ConversationKind` | Story, Quest, Influence, Skit, Scene, Idle. Used for sorting and UI, except Skit, which the skit system (section 11) plays instead of the talk board. |
| `Owner` | Guid? (actor) | The character this talk belongs to. Talk board uses it. Empty for scene conversations. |
| `Participants` | Guid list (actors) | Everyone who must be in the active party. The owner is always included. |
| `Conditions` | `Condition` list | All must pass for the talk to be available ("when:"). |
| `ExpiryConditions` | `Condition` list | If any passes, the talk is gone for good ("until:"). Checked before Conditions. |
| `Where` | `LocationRule` | Anywhere (default), or only/never at certain location tags. See 3.4. |
| `Requirement` | `Condition` list | The influence gate ("needs:"). Separate from Conditions so the board can tell "not unlocked yet" (hidden) from "unlocked but they won't talk to you" (refused). |
| `RefuseActions` | `PageAction` list | What plays when Conditions pass but Requirement fails ("refuse:"). Empty means the talk stays hidden instead. |
| `Priority` | int | Higher plays first when one character has several talks ready. |
| `Repeatable` | bool | Default false. Seen talks don't come back. |
| `Actions` | `PageAction` list | The talk itself. |

**Seen tracking:** when a conversation finishes, the engine records its Key in the save (`SeenConversations`). A
talk that ends partway (game closed mid-talk) is not marked seen.

### 3.2 New PageActions

The talk body uses existing actions (`BranchAction` already has nested `BranchActions` and `ElseActions`, so
`if:` blocks need nothing new) plus these:

| Action | Fields | Why it's needed |
|---|---|---|
| `DialogueAction` | `Script` (markdown), presentation settings | A whole exchange of lines, plus any question the player answers. See section 8. Replaces Show Text, Show Choices, Input Number and Select Item. |
| `SwitchAction` | `Variable`, `Cases`, `Otherwise` | Branches on a variable's value, one case per value. A choice stores the option's number and a Switch after it decides what happens. See 8.6. |
| `ChangeInfluenceAction` | `Actor`, `Amount` (+/-), `ShowNote` (bool) | Also usable from any map event, e.g. a story scene. |
| `SetInfluenceAction` | `Actor`, `Mode` (set / at least / at most), `Value` | Story events like "Rusk -40, not below 5" or "Garrick reset to 0". |
| `PlayConversationAction` | `Conversation` (Key), or `FirstMatching` (list of Keys) | Lets cutscenes play conversations. `FirstMatching` plays the first one whose conditions pass, for scene payoffs like Rusk's four versions of his last words. |
| `RandomLineAction` | `Lines`: each a `RandomLine` with an optional `Condition` and its own `Actions` | Idle lines: one line is picked at random from those whose condition passes. Built 2026-12-05, see section 6. |

### 3.3 New Conditions

The `Condition` list is polymorphic (`@type`), so these slot in beside the existing ones and work on map event
pages too.

| Condition | Fields | Example |
|---|---|---|
| `InfluenceCondition` | `Actor`, `Comparison`, `Value` | Rusk >= 40 |
| `TierCondition` | `Actor`, `Comparison`, `Tier` | Rusk at Blood Brothers or above |
| `SeenCondition` | `Key`, `Seen` (bool) | seen rusk_05_pits |
| `LocationCondition` | `Tag`, `Is` (bool) | at camp |
| `VariableCondition` (change) | add `Comparison` (=, !=, <, <=, >, >=) | chapter >= 5 |

`VariableCondition` only does "equals" today. Adding a `Comparison` (defaulting to equals, so existing data loads
unchanged) is needed for chapter ranges, and is useful well beyond dialogue. Variables are stored as strings, so
comparisons parse both sides as numbers and fall back to text comparison.

**The existing `Comparison` enum** (used by `BranchAction` for timers) should be reused for all of these.

### 3.4 Location tags (talks anywhere, sometimes camp only)

Each map and map area gets a `Tags` list of free text: `camp`, `town`, `dungeon`, `cortel`, `capital_camp`. A game
defines whatever tags it wants.

- The **current location tags** are the active map's tags plus the tags of any area the player is standing in.
- A game can also add tags at runtime with a new `LocationTagAction` (add/remove), for a "make camp" command that
  turns any spot into a camp.
- `LocationRule` on a conversation: `Anywhere`, `OnlyAt` (any of these tags), or `NeverAt` (none of these tags).

So most talks are `Anywhere`, and the ones a story path needs at camp are `OnlyAt: camp`. Rusk's cradle talk works
on the road or at camp, but a game could insist on camp.

**Blocking talks entirely:** a map or area tagged `no_talk` (name set in Relationship settings) hides the talk menu
and balloons, for cutscenes, boss rooms and similar. A Location Tag action turning `no_talk` on does the same anywhere.

**Built in step 4 (2026-12-04):** Map Settings and the area editor have a Location tags box (tags with commas between
them). `LocationTagService` gives the tags on now: the map's, those of every area the player's feet overlap (any area
type, any level), and `LocationTagsAdded`. Tags are matched ignoring capitals. `LocationCondition` and
`LocationTagAction` are in the editor's condition and action menus (Location Tag, under Message). The If action has a
Location condition too (2026-12-05): a tag, and Is here or not.

### 3.5 Relationship settings (optional module)

`Settings\Relationships.data`. If there are no entries, influence is off and none of its UI appears.

**Built in step 3 (2026-12-04):** the editor's Relationships page (Settings menu) edits all of this: the module card
(on or off, the notes and their wording, Show Numbers) and one card per actor (range, start, tiers, burned bridge and
other tier names). Built: `Enabled`, `ShowNotes`, `NoteTexts` (as `ApproveText` and `DisapproveText`), `ShowNumbers`,
and every `RelationshipEntry` field; `BurnAt` comes with a `Burns` tick box. `ShowTierInMenu` waits for a party menu.
Step 4 added a Talk board card with `OneNewTalkAtATime`, `ChapterVariable` (default `chapter`), `RefreshOnMapChange`
(default off), `NoTalkTag` and `TalkBalloonId` (the balloon icon shown over party members on the map; Tale of Betrayal
uses Exclamation until a speech balloon exists), and `TalkBalloonSeconds` (the gap before a balloon shows again over the same person, default 6). The talk board works with influence switched off. `InfluenceService` keeps each value in
range, starts it at `Start` the first time it's needed, and sets the burn switch whenever it reaches `BurnAt`. The
notes show in the top right corner. Tier conditions keep the tier by its place (1 at the bottom), so they still work
while another set of tier names is in use. If has Influence and Influence Tier conditions as well, and influence is
kept in saves.

| Property | Meaning |
|---|---|
| `Enabled` | Master switch. |
| `Entries` | One `RelationshipEntry` per actor that has influence. |
| `ShowNotes` | Show "Rusk approves." when influence changes. |
| `NoteTexts` | Wording for up and down, with `{name}`. Defaults "{name} approves." / "{name} disapproves." |
| `ShowTierInMenu` | Show each actor's tier name in the party menu. |
| `ShowNumbers` | Show the raw number too (off by default, useful for debugging). |
| `OneNewTalkAtATime` | Talk board pacing rule (section 6). |
| `ChapterVariable` | The variable whose change refreshes the board. Default `chapter`. |
| `RefreshOnMapChange` | A map change refreshes the board too. Default off. |
| `NoTalkTag` | The location tag that blocks talking. Default `no_talk`. |
| `TalkBalloonId` | The balloon shown over a party member on the map who has something new. None shows no balloon. |

`RelationshipEntry`:

| Property | Meaning |
|---|---|
| `Actor` | Guid of the actor. |
| `Min`, `Max`, `Start` | Range and starting value. Tale of Betrayal uses 0-100. |
| `Tiers` | Ordered list of `{ Name, From }`. A value belongs to the highest tier whose `From` it reaches. |
| `BurnAt` | Optional. If influence ever reaches this value (Tale of Betrayal: 0), set the burn switch. |
| `BurnSwitch` | Switch name, e.g. `rusk_burned`. Stays on even if influence recovers. |
| `TierSets` | Optional extra tier lists, switched by a switch. For Garrick's Act 2 / after-betrayal names. |

Burned bridges are just a switch, so quest talks check it with an ordinary `SwitchCondition`. The engine doesn't
need to know what "burned" means.

### 3.6 Save data

Added to the save file (and to `IGameStateService` at runtime):

| Field | Type |
|---|---|
| `Influence` | `Dictionary<Guid, int>` |
| `SeenConversations` | `HashSet<string>` |
| `LocationTagsAdded` | `HashSet<string>` (runtime tags from `LocationTagAction`) |
| `TalkLog` | ordered list of seen conversation Keys, for an optional "past talks" menu |
| `TalkPacing` | `Dictionary<Guid, string>`: each actor who has had their new talk, with the chapter variable's value then |

Step 2 added `SeenConversations` (Keys, capitals ignored) and `TalkLog` to `IGameStateService`, and the save system
(`Docs\SaveSystem.md`) keeps both. `Influence` and `LocationTagsAdded` must be added to `SaveFile` when steps 3 and
4 build them; both are in it now, with `TalkPacing`. A
conversation is marked seen when its list runs to the end; Exit Page Actions inside it cuts it short, so it isn't.

**Conversation Seen** works as a page condition (`SeenCondition`) and as an If condition, both picking the
conversation by Key, with "Seen" unticked meaning "not seen yet". **Variable comparisons:** `VariableCondition` and
If's Variable condition have a Comparison (equals, not equals, greater or less than, or equal); `NotEquals` was added
to the end of the shared `Comparison` list so saved values keep their meaning. `ValueComparison` does the comparing
for both.

---

## 4. How a talk becomes available

For each conversation, in order:

1. **Expired?** If `SeenConversations` has it and it isn't Repeatable, or any `ExpiryCondition` passes, it's gone.
2. **Unlocked?** All `Conditions` pass, every `Participant` is in the active party, and the `Where` rule matches the
   current location tags. If not, it's hidden (it may unlock later).
3. **Allowed?** All `Requirement` conditions pass. If they do, the talk is **Ready**. If not, it's **Refused**
   (when it has RefuseActions) or hidden (when it doesn't).

Ready and Refused both show the character as having something to talk about; Refused just plays the refuse line
instead. That's how the player learns they're locked out.

## 5. Running a talk (GameEngine)

### ActionRunner

Runs a `PageAction` list one action at a time. Some actions finish instantly (Set Switch, Change Influence); others
wait (a Dialogue block waits until its last line is read and its question answered, Battle waits for the battle to
end).

- One runner instance per running list, with a stack for nested lists (branches, switch cases).
- While dialogue is on screen the player can't move, but the map keeps living behind it: NPCs walk, torches flicker
  and parallel pages run. A cutscene that needs everything still says so itself.
- Map event pages and conversations both use it. This is the shared piece.

### ConversationService

- `Play(run, conversation)`: runs `Actions` on top of the page. On finish, marks seen, adds to the talk log.
- `PlayRefusal(run, conversation)`: runs `RefuseActions`. Doesn't mark anything seen.
- `Find(key)`: Keys ignore capitals. Play Conversation's First Matching uses it with the talk's conditions and people.

### InfluenceService

- `Get(actor)`, `Change(actor, amount, showNote)`, `Set(actor, mode, value)`, `Tier(actor)`.
- Clamps to Min/Max. Checks `BurnAt` after every change. Raises an `InfluenceChanged` event the UI listens to for
  notes.

### UI

| Piece | Notes |
|---|---|
| Dialogue window and ask panels | See section 8. Shared with map events. |
| Influence note | Small, in a corner, fades after a couple of seconds. Stacks if several change at once. |
| Talk menu | A menu entry listing party members, with a marker on anyone Ready or Refused. Picking one asks the talk board what to play. **Built (step 4):** there is no game menu yet, so T opens it on the map (`TalkMenu`, a screen layer that pauses the game); it lists the active party except the leader with a gold "New" marker, Enter talks, Escape or T closes. It runs a Talk action as a page of the player's (`PageRunner.Talk`). It won't open while the player is busy, in battle, where talking is blocked, or when no conversation has an owner. It becomes the Talk entry of the game menu once there is one. |
| Field balloons | There are no party followers on the map (decided 2026-12-04, the look isn't wanted). Where party members stand on a map as NPCs, such as at camp, that NPC shows a speech balloon when they have a Ready or Refused talk. Everywhere else the talk menu's marker does the job. Uses the existing balloon icons. **Built (step 4):** an entity whose active page has a Talk action (at its top level) shows `TalkBalloonId` while that actor has something new, replayed each time it finishes; checked twice a second (`TalkBalloons`). Walking up and pressing confirm runs the page, so the Talk plays. |

---

## 6. The talk board (TalkBoardService)

Answers one question: **"The player wants to talk to this character. What plays?"**

1. Collect every conversation whose `Owner` is this character and which is Ready or Refused (section 4).
2. Highest `Priority` first; ties go to the lowest Id (the order they were written in).
3. If one is Ready, play it. If only Refused ones exist, play the top one's refusal.
4. If nothing, play the character's Idle conversation (Kind = Idle, which can use RandomLineAction and tier
   conditions).

**Pacing (`OneNewTalkAtATime`):** when on, a character only offers one new Ready talk until the player either sees
it or the board refreshes. The board refreshes on: resting, a chapter variable change, a map change, or a
`RefreshTalkBoardAction`. Without this, a player who ignored Rusk for three chapters would get a backlog all at once.

**Built in step 4 (2026-12-04):** `TalkBoardService` and the `TalkAction` ("Talk: Rusk", under Message). A talk the
board played that runs to its end (not a repeatable or idle one) puts the actor in `TalkPacing` with the chapter
variable's value; while it's there and the value hasn't changed, the actor offers nothing new and no refusals, only
their idle talk. Refreshing empties it: Refresh Talk Board (put it on whatever counts as resting), a new chapter value,
and a map change only when `RefreshOnMapChange` is on (off by default, since PartyTalk.md paces by rest and story, and
a map change would undo the pacing). Repeatable talks are offered every time but never count as new. Idle talks (Kind
Idle) ignore Seen and Repeatable; the best one whose conditions, people and place match plays. Skit talks are left to
the skit system. The state is worked out when asked (opening the menu, talking, the balloon check), never every update.
**Random Line (built 2026-12-05):** Random Line (under Message) holds lines, each with an optional condition (any page
condition, checked against the page's entity) and its own actions, usually one Dialogue block, so a line can be a
window or bubbles. In the page list it shows like a Switch: a "Line 2 · when ..." row per line with its actions under it.
Its editor adds and removes lines and sets each one's condition; a new one starts with two lines. One line is picked at
random from those whose condition passes, and the line picked last time isn't picked again while another one can be
(remembered for the session, not saved). Put it in an idle talk so a character doesn't say the same thing every time.

**When the board is recalculated:** after any switch, variable, influence, party or location change. It's cheap
(conditions only), so recalculating per change is fine; it shouldn't run every frame.

**Talk Check (built 2026-12-05):** in a test play from the editor (never in a real game), F2 on the map opens a panel
for everyone who owns a talk, the party first. Left and Right change character, Up and Down scroll, Escape or F2 closes.
The top line says whether they're in the party, the tags here, the chapter variable's value, whether they've had their
new talk, and whether talking is blocked. Each talk shows its key and title, its state in colour, its kind and priority,
and the reason: seen already, the expiry that passed, who isn't in the party, the place it needs against the tags here,
the condition that fails, or the requirement it needs. The talk that plays if the player talks to them now is outlined
in gold. `TalkBoardService.Explain` gives the reports. The original note: in a debug build, a panel lists every conversation for a character with its state (Expired, Hidden,
Refused, Ready) and which condition failed. This will matter: with hundreds of talks, "why isn't this showing up?"
will be the most common question.

---

## 7. Editor (GameMaker)

### Conversations page

- **Left:** list of conversations, filterable by owner, kind and text search. Grouped by owner.
- **Top right:** the settings from 3.1 (key, title, kind, owner, participants, where, priority, repeatable), with
  the existing condition editor for Conditions, Expiry and Requirement.
- **Bottom right:** the action list, using the existing event action editor, plus editors for the new actions.
  A Dialogue block shows its lines in the list (`Rusk (eyeroll): You said it was a small cave.`) so a talk reads
  like the script.
- **Preview** (built 2026-12-06): plays the conversation from the top in the game's own dialogue box, without
  running the game. Questions are answered with the keys, and the talk runs on the Dialogue editor's test values
  (influence, switches, variables, money, renames), which it changes as it plays: Switch, If, Set Switch / Variable,
  Change and Set Influence, Random Line, Play Conversation and Exit all run. An If the preview can't check (an actor
  in the party, a seen talk, an item) asks which way to go, and actions that only do something in the game are listed
  as skipped. A log beside the picture says what happened.

### Skit settings

On the Relationships page, beside the talk board (built 2026-12-06): every setting from 11.7, saved to
`Settings\Skits.data`.

### Relationships page

The settings from 3.5: the actor list, each actor's range, start value, tiers and burn rule.

### Actor face names

Dialogue lines find faces by expression name or number, so each actor keeps a list of faces: a name and a large
portrait each (8.13), the first being the default. The Actors page's Dialogue tab shows them as tiles (the picture,
its number and a name box) that can be dragged into order, with **Add Faces...** to pick several pictures at once.
A file named like `rusk_face_6_eyeroll.png` is sorted as face 6 and named `eyeroll`; pictures from outside the game
folder are copied into `Graphics\Portraits\<actor>`. The same tab picks the actor's typing voice (8.9), with a
button to hear it. The actor's card warns about faces with no name, two faces with the same name, and pictures
that can't be found.

### Script import

`Import Script...` on the Conversations page reads a Markdown (`.md`) talk file in the format from `PartyTalk.md` section 5.

- Each `## Title` with a `` `key` `` under it becomes a Conversation. If one with the same Key exists, the importer
  shows a diff and asks before replacing it.
- Unknown faces, actors, flags or keys are listed as warnings, not errors, so a half-finished script still imports.
- Runs of lines become Dialogue blocks, copied as they are: the script format and the Dialogue markdown are the
  same language (section 8.2).
- A `**Choose:**` whose options have lines nested under them is split the way section 8.6 describes: the Dialogue
  block ends with the choice (stored in a variable named after the talk's key, e.g. `rusk_01_crab_choice`), and a
  Switch follows with one case per option holding that option's nested lines.
- `**Sets:**` flags become `FlowAction` switch changes. `` `Rusk +3` `` becomes `ChangeInfluenceAction` (inside the
  option's case when it's on an option). `**If** ...:` blocks become `BranchAction`s.
- Lines in a script that aren't inside a talk (notes, the payoff sections) are ignored unless they're in a
  `-- if ... --` payoff block, which becomes a Scene conversation.

**Export Script** does the reverse, so a talk edited in the editor can be sent back out for rewriting. Export
should exist, but the editor's data is the source of truth once imported.

**Built (step 7, 2026-12-06).** `ScriptImporter`, `ScriptExporter` and `ScriptClauses` in `GameLibrary/Dialogue/Scripts`;
the Import Script popup in the editor. All seven scripts in the game's `Dialogue` folder import, export and import
again unchanged; `Rusk.md` and `Skits.md` import with no warnings.

- **The file's title** says whose talks they are (`# Rusk: Talks`): the owner of every talk, and the first of its
  Participants. `# Skits` makes every talk a skit with no owner, its blocks in the Skit style. `# Talks` (an export
  of mixed owners) leaves each talk to say its own owner.
- **Sections:** talks under a `# ...Influence...` heading are Influence talks, the rest Story; a `> **Quest talk...**`
  note makes a talk a Quest talk with priority 5.
- **When:** `chapter 5` is chapter >= 5 and `chapter 5-12` a range (the chapter variable from the Relationships
  page); `before chapter 16` is < 16. `in party Aeron, Odette` adds people to Participants; `not in party X` is a
  condition. `place camp` (and `at camp`) sets Where to only those tags, `not place ...` to never. `flag x`,
  `not flag x`, `after x` (on) and `before x` (off) are switches; `seen key`, `not seen key`; `Rusk ≥ 40` is
  influence, `Rusk tier ≥ Brothers` a tier; `name op value` for any other variable; a bare word is a switch that's on.
  Notes in brackets are skipped. `or` can't be said (every condition must pass) and is a warning.
- **Until** and **Needs** take the same words as conditions. **If refused:** is a one-line Dialogue block.
  **Stage:** names the people in order, and keeps the busts in that order.
- **Settings the editor has** can be written too, and an export writes them when they aren't the default:
  `**Kind:**`, `**Owner:**` (or `none`), `**Priority:**`, `**Repeatable:** yes`, `**Mandatory:** yes`, `**Prompt:**`,
  `**Waits:**`.
- **Choices:** the variable is `<key>_choice`, then `<key>_choice_2` and so on, unless the script names one
  (``**Choose:** `skit_ch12_tea_choice` ``). Only options with lines or influence get a case.
- **Influence** after a line splits the block there, so the change comes right after that line. On an option it's
  the first thing in the option's case.
- **If** with `and` is an If inside an If. `**Otherwise:**` right after an If's list is its Else (with `and`, every
  level gets it, so it plays when any part fails).
- **More actions:** `**Sets:**` takes `` `flag` `` or `` `variable = value` ``, `**Clears:**` turns flags off,
  `**Play:** `key`` plays a talk and `**Play first of:**` the first that matches, and `**One of:**` with
  `- ▸ when <condition>` (or `- ▸ any time`) options and lines under each is a Random Line.
- **Scene Payoffs:** each group of `### If ...` / `### Otherwise` (or `### Always`) blocks after a `>` note becomes
  Scene talks keyed `<owner>_payoff_1`, `_2`... (with the group number when there's more than one group), titled from
  the note. A note after the import lists the keys for one Play Conversation set to the first that matches.
- **Idle Lines:** groups headed by tier names (`### Brothers / Blood Brothers`) become one Random Line in the
  owner's `<owner>_idle` talk, one line per item, with the tier condition (one tier, or a run from the top or the
  bottom). A group that isn't tiers but has a condition in brackets (`### Burned (flag rusk_burned, ...)`) becomes its
  own Idle talk, `<owner>_idle_burned`, priority 1, played in full.
- **Warnings** carry the script's line: unknown actors and tiers, conditions it can't read, a talk with no key,
  repeated keys, keys mentioned (`seen`, Play) that no talk has, and everything the Dialogue editor would flag in a
  block (unknown faces and speakers).
- **The popup** lists every talk: new ones ticked, ones the game already has unticked (Tick all, Only new, None),
  ones that match the game greyed out. The picked talk shows its warnings and, line by line, the game's version
  against the script's (both written by the exporter, red going and green coming in). A replaced talk keeps its
  Guid, Id and place in the list.
- **Export** writes the talks the list is showing (so filter to Rusk and export to get `Rusk.md`). Whatever a script
  can't say (an action like Change Item, a condition like Party Has Item, a refusal longer than one line, a Switch
  case that isn't an option) is written as a `>` note, and the editor lists them after saving.

---

## 8. The text system (Dialogue blocks)

Agreed on 2026-12-03. The old Show Text, Show Choices, Input Number and Select Item actions were copied from RPG
Maker and are removed. In their place are two actions: **Dialogue**, which holds a whole exchange written in
markdown, and **Switch**, which branches on a variable.

### 8.1 Principles

- **Write dialogue like a script.** One Dialogue block holds a whole exchange, not one line per action. A talk
  reads in the editor the way it reads in `Rusk.md`.
- **Words in markdown, logic in actions.** The markdown holds what's said, how it looks and the question the
  player answers. Everything that changes the game (items, switches, influence, transfers, branching) stays as
  actions between blocks, where the editor can check it.
- **One language everywhere.** The Dialogue markdown is the script format from `PartyTalk.md` section 5, so a run
  of script lines can be pasted straight into a block, and script import copies them unchanged.
- **The preview is the game.** The editor draws a block with the same control the game uses, so what you see
  while writing is exactly what the player sees.
- **Simple by default, deep when needed.** A plain line needs nothing but `**Rusk**: text`. Tags, conditions and
  styling are there when a scene wants them.

### 8.2 The markdown

````markdown
**Rusk** *(eyeroll)*: You said it was a *small* cave.

**Tavren** *(sheepish)*: It looked small from outside.

**Rusk** *(angry)*: Everything looks small from outside, **Tavren**.

The torches gutter. Something below shifts its weight.

**Rusk**: So. Do we go down, or not?

**Choose:** `cave_choice`
- We go now.
- Not yet.
- Ask about the noise. {if seen_noise}
````

| Write | Means |
|---|---|
| `**Name** *(expression)*: text` | A spoken line. The canonical form, the one the editor writes and the scripts use. |
| `Name (expression): text` | Shorthand for the same line, quicker to type. The editor tidies it into the canonical form. |
| `**Name**: text` | A line with the speaker's default face (their first expression). |
| A paragraph with no speaker | Narration: shown in the window with no name and no face. |
| `*A line in italics on its own.*` | A stage direction for the writer. Not shown in game (it's what the actions around the block do). |
| `> a note` | A note for the writer. Not shown in game. |
| A blank line | Ends a box. Every paragraph is its own box. |
| A line break inside a paragraph | A line break inside the box. |
| `---` | A beat: the window closes for a moment and opens again, for a pause in the scene. |

A paragraph too long for the window carries on in the next box by itself, so the writer never counts characters.

### 8.3 Speakers and faces

- **An actor:** `**Rusk**` matches the actor with that name and shows their current name (after any renames) and
  their face sheet. `**{actor:3}**` picks the actor by database Id instead.
- **Expressions:** `*(eyeroll)*` picks the face by its expression name from the actor's face list (section 7,
  Actor face names). `*(4)*` picks it by cell number instead. Leaving it out uses the actor's first face.
- **Anyone else:** a name that isn't an actor (`**Harbour Guard**`) is a free speaker. When the block is on an
  entity's page it shows that page's face (the page's Face Image), or no face when it has none.
  `*(no face)*` hides it.
- **Which side:** faces show on the left by default. `*(eyeroll, right)*` puts this line's face on the right, and
  the block can be set to alternate sides between speakers (8.8).

### 8.4 Printing values

Everything printed is written `{kind:name}`. A name can always be swapped for the database Id (a plain number),
which keeps working if the thing is renamed. Autocomplete only offers names.

| Write | Shows |
|---|---|
| `{var:chapter}` | The variable's value. |
| `{switch:gate_open}` | `on` or `off`, or your own words: `{switch:gate_open\|open\|shut}`. |
| `{actor:Rusk}` or `{actor:3}` | The actor's current name. |
| `{Tavren.nickname}` | The actor's nickname from the Actors page (Tav). Their current name when they have no nickname or were renamed in game. |
| `{actor:Rusk.level}` | Also `.class`, `.life`, `.maxlife`, `.mana`, `.maxmana`, `.exp`, and any attribute by name (`.power`). |
| `{party:1}` | The actor at that place in the active party. `{leader}` is the same as `{party:1}`. |
| `{item:Potion}` | The item's name with its icon in the text. Works for consumables, ingredients, materials and equipment. |
| `{item:Potion.count}` | How many the party carries. |
| `{money}`, `{currency}` | The party's money (formatted the way money shows everywhere else) and the money's name from the Terms page. |
| `{arte:…}`, `{state:…}`, `{enemy:…}`, `{class:…}` | Their names, with their icons where they have one. |
| `{map}` | The current map's name. |
| `{influence:Rusk}`, `{tier:Rusk}` | When the influence module is on: the number and the tier name. |

- **Shorthand:** `{Rusk}` on its own is `{actor:Rusk}`, since that's the one written most. The tag words below
  (`pause`, `wait`, `color` and so on) are reserved, so they always mean the tag.
- **Nesting:** `{item:{var:picked}}` prints the item whose id the variable holds, for example after an item picker.
- **Fallbacks:** `{var:nickname|stranger}` shows `stranger` when the variable is empty or missing.
- **Numbers** are shown with separators (`1,250`).
- **Broken references** (a misspelt name, an Id that doesn't exist) show in red with a warning in the editor. In
  game they print nothing rather than the raw tag.
- **Renames:** renaming an actor, item or the like in the database offers to update every Dialogue block that uses
  the old name. References by Id never need updating. The names are remembered when the game loads and after each
  save; before the next save (or test play) the editor lists what was renamed and how many blocks still use an old
  name, and changes them when the writer says Update. It covers actors (speakers, the one answering, `{Rusk}` and
  the actor, influence and tier tags), items of every kind, artes, states, enemies and classes.

### 8.5 Styling and pacing

| Write | Does |
|---|---|
| `*italic*`, `**bold**` | Italic and bold text. (`**Name**` at the start of a paragraph is the speaker, anywhere else it's bold.) |
| `==word==` | Highlight: the game's highlight colour, for key names and places. |
| `{color:gold}text{/color}` | A colour by name. The named colours are set once for the game (Terms page), so a game keeps one palette. |
| `{big}text{/big}`, `{small}text{/small}` | Bigger text for shouting, smaller for muttering. |
| `{slow}text{/slow}`, `{fast}text{/fast}` | Types this part slower or faster, for a dramatic line or a rushed one. |
| `{pause}`, `{pause:1.5}` | Stops typing for a moment (a quarter second) or a number of seconds. |
| `{wait}` | Stops until the player presses the key, then carries on in the same box. |
| `{face:happy}` | Changes the speaker's face at this point in the line, while it types: a face name, its number, or `none` to hide the picture. The next paragraph starts with its own face. Speech bubbles have no faces, so they ignore it. |
| `{auto}` | The box moves on by itself after the player has had time to read it, without a key press. |

### 8.6 Asking the player

A question goes at the end of a block. The last box stays on screen while the player answers. Every answer goes
into a variable, and the page branches on it afterwards with a Switch.

| Write | Asks | Stores |
|---|---|---|
| ``**Choose:** `var` `` and a `-` list under it | Pick one option. | The option's number: 1 for the first, 2 for the second. 0 when cancelled. |
| ``**Number:** `var` \| 3 digits`` | Enter a number, digit by digit. | The number. |
| ``**Text:** `var` \| 12 letters`` | Type text, such as a name. `\| starts {actor:Tavren}` fills in a starting text. | The text typed. |
| ``**Item:** `var` `` | Pick something the party carries. `\| consumables` (or ingredients, materials, equipment) limits the list. | The item's database Id. 0 when cancelled. |

Options for **Choose**:

- `- Ask about the noise. {if seen_noise}` only shows the option when the condition passes. `{if not seen_noise}`
  is the reverse. Conditions use the same words as the value tags: `{if var:chapter >= 5}`,
  `{if item:Rope.count > 0}`, `{if influence:Rusk >= 40}`.
- `{if seen_noise, grey}` shows the option greyed out instead of hiding it, so the player sees what they can't pick
  yet.
- **Options are numbered in the order they're written, not the order they appear.** A hidden option 2 doesn't
  turn option 3 into option 2, so the Switch after it never shifts.
- Settings follow the variable, each after a `|` (the older `·` still works). The editor's autocomplete lists them
  when you type the `|`.
- `| cancel` after the variable lets Escape cancel the question (it stores 0). Without it, Escape does nothing.
- `{default}` on an option starts the cursor there. Otherwise the cursor starts on the first option shown.

**Who answers (picked 2026-12-03):** while the player answers, the one answering stands across from the last
speaker, so a choice reads as a reply. The last speaker keeps their bust and their line in the window; the one
answering stands on the other side with the ask panel beside them, toward the middle (the options get up to 500 px
there).

- Left out, the party leader answers, with their default face. So every question shows Tavren unless it says
  otherwise.
- `| Tavren (sheepish)` (or `| **Tavren** *(sheepish)*`, or `| {party:2}`) names who answers and the face to show.
- `| no face` shows nobody: the ask panel sits on the side away from the speaker's bust, as before.
- When the one answering said the last line themselves, their one bust is enough.
- A question with no lines before it puts the one answering on the block's face side.

**Long options:** the options panel sits above the window on the side away from the bust (beside the one answering,
when someone is). It is as wide as it
needs to be, up to about half the screen (600 px in a 1280 view); a longer option wraps onto more lines and its
whole row is highlighted. If the options don't fit between the window and the top of the screen, the panel shows
as many as fit and scrolls as the cursor moves, with an arrow at the top or bottom when there are more. The editor
warns about an option over about 120 characters, since that's usually a line of dialogue that belongs before the
question.

### 8.7 Switch

`SwitchAction` branches on one variable. Each case lists one or more values and holds its own actions; `Otherwise`
holds the actions for any value no case matched, and can be left out.

```
Dialogue
   Rusk: So. Do we go down, or not?
   Choose: cave_choice  (We go now. / Not yet. / Ask about the noise.)
Switch: cave_choice
   Case 1 · We go now.
      Dialogue  Rusk: Finally.
      Transfer Player → Cave B1
   Case 2 · Not yet.
      Dialogue  Rusk (eyeroll): Of course not.
   Case 3 · Ask about the noise.
      Dialogue  Rusk: You heard that too?
   Otherwise
End
```

- **Matching:** when both the variable and the case value are numbers, they're compared as numbers (`5` matches
  `05`). Otherwise as text, ignoring capitals, so a typed `odette` matches a case of `Odette`. A case can hold
  several values (`1, 3`).
- **Made for you:** when the variable is one a Choose in the block just above fills, the editor offers
  "Add cases from choice", which makes one case per option. Every case is labelled with its option's text, so the
  page reads like the script.
- Switch works on any variable (a chapter number, a typed name, an item Id), not just choices.
- In the page list a Switch shows like If does: its case rows, `Otherwise` and `End`, each with its own
  "add here" row, and actions can be dragged into and out of cases.

### 8.8 How it looks

Each Dialogue block has a few settings beside its markdown. All are optional.

| Setting | Choices |
|---|---|
| Position | Bottom (default), Middle, Top. |
| Background | Window (default), Dim (a dark strip, for scenes over the map), None (text alone, for narration over black). |
| Face side | Left (default), Right, or Alternate (speakers swap sides as the talk goes back and forth). |
| Style | Window (default) or Bubble (8.10). |

The window uses the game's shared interface look (the dark panel with a gold edge from the battle HUD), so
dialogue, menus and the HUD feel like one interface. The layout (a bust on top, the name inside) is in 8.13.

- Text types out letter by letter. The whole box is laid out first and the letters are revealed in place, so
  words never jump to the next line partway through.
- Back-to-back boxes, and back-to-back Dialogue blocks with only instant actions between them, keep the window open
  instead of closing and reopening it.
- An arrow in the corner shows when the box is waiting for the key.

### 8.9 Player controls and settings

| Control | Does |
|---|---|
| Enter or Space | Shows the rest of the box at once while it's typing, moves to the next box once it's done. |
| Hold the fast-forward key (Shift) | Races through the text. |
| Backlog key (L) | Opens a scrollable log of the recent lines, with names and faces. |
| Arrows, Enter, Escape | Move, pick and cancel in the ask panels. |

**Backlog (built 2026-12-03):** L opens it whenever the window waits on the player, except while they type an answer.
It dims the screen and lists the last lines, newest at the bottom, each with the speaker's small face and name; the
player's answers are in it too, marked with the option arrow and said by whoever answered. Up and Down scroll a line at
a time, and L, Escape or Enter closes it. The window stands still behind it. It keeps the last 80 lines for the
session (not saved).

Game settings (Terms page): text speed (letters per second, or instant), the highlight colour and the named colour
palette, and the cursor and confirm sounds. Player options (in the game's options menu, later): text speed and
auto-advance.

**Voices:** each actor can have a typing sound (a short sound effect played every few letters, with a slight random
pitch) so every character sounds different even without voice acting. A voice clip slot per line
(`{voice:file}`) can come later without changing anything else.

### 8.10 Bubbles (built 2026-12-04)

A block with the Bubble style shows its lines as speech bubbles over the speaker's head instead of in the window.
A bubble block can be set not to wait ("Wait until the last bubble has faded", on by default), so the player keeps
walking while townspeople chat or a party member makes a remark. Bubbles can't ask questions: the editor warns, and
the game leaves the question out.

**Who it's over:** the party leader's lines go over the player, and everyone else's over the entity whose page it is.
There are no party followers on the map, and there won't be (decided 2026-12-04), so a party member who isn't leading speaks over the entity whose page it is. A party remark meant for the road can go on a page of the party member's own NPC, or be written as the leader's line.

Position, Background and Face Side don't apply to a bubble block, so the editor greys them out. Its preview shows the
game's own bubble over a stand-in speaker in the middle of the view.

How they look (mockup on the canvas): the same dark panel and gold edge as the window, with rounded corners and a
small tail pointing down at the speaker's head. The bubble and its tail are one solid shape: the gold edge runs
around the outside of both, with no line where the tail meets the bubble. A bubble holds one short line, up to about 300 px wide before it
wraps. The speaker's name sits small in gold above the text when it helps (a party member), and is left off for
townspeople. There's no face, since the sprite is right there.

- Bubbles follow the speaker as they move, and stay on screen at the edges.
- Several can show at once (two townspeople chatting); later ones are placed so they don't cover earlier ones.
- Each line types out, stays long enough to read (based on its length), then fades, and the next line in the block
  follows.
- A bubble block that waits still lets the map run, but the page waits until its last line has faded.
- Bubbles hide while the dialogue window is open, so they never compete with a real conversation.

### 8.11 Code layout

| Piece | Where | Does |
|---|---|---|
| `DialogueAction` | GameLibrary | `Script` (the markdown) and the settings from 8.8. |
| `SwitchAction`, `SwitchCase` | GameLibrary | `Variable`, `Cases` (`Values` + `Actions`), `Otherwise` actions. |
| `DialogueParser` | GameLibrary | Markdown in, a `DialogueScript` out: boxes (speaker, expression, side, text runs, tags, pauses) and the question, plus warnings with line numbers. Used by the engine, the editor preview and script import. |
| `IDialogueValues` | GameLibrary | Answers the value tags and conditions. The engine answers from the game state, the editor from the database plus the preview's test values. |
| `DialogueBox` control | GameLibrary | Draws one box: face, name, styled text, the arrow, the ask panels. The game and the editor's preview both use it. The interface look (`Interface.xaml`) moves to GameLibrary so both can share it. |
| `DialogueWindow` | GameEngine | The screen layer: typing, key handling, keeping the window open between blocks, the backlog. |
| `DialogueBubbles` | GameEngine | The bubbles' screen layer: one track per playing Bubble block, typing, holding, fading, following the speaker each update. |
| `DialogueBubbleLayout`, `DialogueBubbleModel`, `DialogueBubblesView` | GameLibrary | The bubbles' sizes, placing (on screen, clear of earlier bubbles, the tail kept on the head) and one-piece shape, and the view both the game and the preview draw. |
| `DialogueHandler`, `SwitchHandler` | GameEngine | Run the two actions in the action runner. A Bubble block goes to `DialogueBubbles`. |
| `DialogueRenameService` | GameMaker | The rename updates from 8.4. |
| Actor additions | GameLibrary | `FaceExpressions` (a name per face cell) and `VoiceSfx`. |
| Dialogue editor | GameMaker | Section 8.12. |

The four old actions are deleted, along with their editor panels. `PageActionListConverter` leaves out any action
whose type no longer exists when a page loads, so old data loads rather than failing. None were left in Tale of
Betrayal's data on 2026-12-04.

### 8.12 The Dialogue editor

Opened from a Dialogue block in any action list (map pages, conversations, battle pages).

- **Left:** the markdown, with colours for speakers, expressions, tags and the question.
- **Autocomplete:** typing `**` (or a new paragraph) offers actor names; `*(` offers that actor's expressions with
  a small picture of each face; `{` offers the tag kinds, then the actual names from the database; `` ` `` after
  an ask offers variables already used in the game.
- **Right:** the live preview, drawn by the game's own `DialogueBox`. It follows the cursor (the box being typed
  in is the one shown), and can be clicked through like the game, including the question.
- **Test values:** a small panel under the preview to fake variables, switches, money, renames and influence, so
  every version of a line can be checked.
- **Warnings:** everything the parser flagged (unknown speaker, expression, tag or variable) listed under the
  editor; clicking one jumps to its line.
- **In the page list,** the block shows its lines (`Rusk (eyeroll): You said...`) so a page reads like the script.
- **Writing guide:** a "How to write dialogue" button swaps the preview for a guide to everything the markdown can
  hold, with a search box and an Insert button on each example. An empty block opens with the guide showing, so a
  new writer sees it first.

### 8.13 The look (picked 2026-12-03)

From the mockups (Dialogue Window Mockups canvas):

- **A large bust stands on top of the window.** The speaker's portrait (about 340 px in a 1280×720 view) sits on
  the window's top edge on the speaker's side, so the character is big and the scene feels lively. The window's
  text runs the full width under it.
- **The name is inside the window,** on its first line in the highlight gold, above the text.
- **Portraits:** the bust uses the actor's full-size transparent faces (the 1024 px art in
  `Graphics\Portraits\<Name>`), not the 144 px battle HUD cells. Each actor's face list (section 7) therefore points at the
  large faces, and the HUD keeps using the small sheet.
- A line with no face (narration, a free speaker without a page face) has no bust; the window is the same.
- The ask panels (Number, Text, Item) look as in the mockup: the shared dark panel, the selected entry outlined in
  the highlight gold.

---

## 9. Build order

Each step ends with something playable, using Rusk's script as the test.

| Step | Build | Test |
|---|---|---|
| 0 (built) | The text system (section 8): parser, `DialogueAction`, `SwitchAction`, dialogue window and ask panels, value tags, actor expression names, the Dialogue editor with its live preview. The old text actions are removed | A map NPC plays `rusk_01_crab` pasted from `Rusk.md`, its choice feeding a Switch |
| 1 (built) | Conversation data, `PlayConversationAction` | A map event plays the `rusk_01_crab` Conversation |
| 2 (built) | `VariableCondition` comparisons, `SeenCondition`, save data | `rusk_04_crossing` plays its "I said tomorrow" line only after `rusk_03_tomorrow` |
| 3 (built) | Relationship settings, InfluenceService, influence actions and conditions, notes | `rusk_02_ships` choices move Rusk's influence; `rusk_07_cradle` extra line appears at 60+ |
| 4 (built) | Location tags, TalkBoardService, talk menu, balloons, refusals, burn switch | Rusk's quest talks lock at 20/30/40, refuse, and burn at 0 |
| 5 (built) | Skits (section 11): skit settings, `SkitService`, the corner prompt, mandatory skits, the skit layout, the skit log | An optional skit prompts in the corner and plays on the key; a mandatory one plays by itself; both show in the log |
| 6 (built) | Editor: Conversations page (skits included), Relationships page with the Skit settings, preview | Build a talk and a skit by hand in the editor |
| 7 (built) | Script import (and export) | Import all of `Rusk.md` with no warnings |

## 10. Open questions

- **Tavren speaking on his own:** a story question, not an engine one. Fixed lines and choice options are both
  supported either way.
- **Localization:** decided 2026-12-05: later. Text is stored inline for now. If the engine is sold, translatable
  text tables may be wanted, and the Key on each conversation plus a line index would be enough to build them.

**Decided 2026-12-05:**

- **Camp is a real scene.** Tale of Betrayal has campfire scenes at set points in the story (listed in Story.md,
  "Campfires and rest stops"): a small camp map tagged `camp`, the party sitting around the fire as NPCs, talks with
  each of them, and sleeping to end it (which runs Refresh Talk Board). Inns and other safe places (Aeron's mansion)
  are rest stops where the party stands around as NPCs in the same way. Both use what's already built: each party
  member is an NPC whose page has a Talk action and the **Actor In Party** condition, so they only appear while
  they're in the party, and the talk balloon shows over anyone with something new. No new engine feature is needed.
  A camp could later get a "sit at the fire" pose for the party's NPCs; that's art, not engine.
- **Voice is the typing sound only.** No voice acting. Each party member gets their own typing voice (8.9, already
  built: the Actors page picks it), a hum or similar short sound that plays as their text types, so each one sounds
  different. The `{voice:file}` tag isn't planned.

---

## 11. Skits

Short chats between party members on the road, in the style of the Tales games' skits (added 2026-12-04). A skit is
optional flavour by default: a small prompt appears in a corner of the screen, and the player presses a key to watch it
or carries on walking and ignores it. Some skits are mandatory and play by themselves, for story beats the player
mustn't miss. Like the rest of this system, skits are an optional module: a game with no skits never shows a prompt.

### 11.1 A skit is a conversation

A skit is a `Conversation` (3.1) with `Kind = Skit`, so it has the same Key, Participants, Conditions, Expiry,
Where, Requirement, Priority and Repeatable, and its body is the same `PageAction` list. That means a skit can do
anything a talk can: change influence, set switches, even ask the player something. It adds:

| Property | Type | Meaning |
|---|---|---|
| `Mandatory` | bool | Plays by itself as soon as it's ready and the moment is safe, with no prompt. Default false. |
| `PromptTitle` | string | The text on the prompt, such as "Crab Feelings". Empty uses the conversation's Title. |
| `Waits` | int (seconds) | Optional. How long the optional prompt stays before it goes away until the next chance. 0 uses the game's setting. |
| `FixedOrder` | bool | The busts stand in the order of the owner and `Participants` instead of the order people first speak in (11.5). |

Participants matter more here than anywhere: a skit only becomes ready while everyone in it is in the active party.

### 11.2 When a skit is ready (SkitService)

The `SkitService` checks the skits whenever the talk board recalculates (section 6) and picks at most one to offer:

1. **Ready** means the same as section 4: not seen (unless Repeatable), not expired, Conditions pass, every
   participant is in the active party, the Where rule matches, and the Requirement passes. A skit whose
   Requirement fails is simply not offered; skits have no refusals.
2. **A safe moment:** the player is free on the field. No dialogue window, no battle, no cutscene or autorun page,
   no transfer, and the map or area isn't tagged `no_talk` (3.4). A map can also be tagged `no_skit` to keep skits
   away while still allowing talks.
3. **Spacing:** after a skit plays (or its prompt goes away), no new prompt for a cooldown (the game's setting,
   counted in seconds the player is free on the field), so skits never queue up back to back.
4. **Choosing:** mandatory skits first, then the highest Priority, then the lowest Id (the order they were written in).

### 11.3 The prompt (optional skits)

- A small panel slides into a corner of the screen (the corner is a game setting, bottom right by default) in the
  shared interface look: the key to press, the word "Skit" (wording from the Terms page) and the skit's prompt title.
- The game doesn't stop. The player keeps walking, and can press the skit key at any time while the prompt shows.
- The prompt goes away after its time is up, or as soon as the skit stops being ready (a participant left the party,
  the player walked into a `no_skit` area). A skit that goes away unplayed isn't marked seen, so it can be offered
  again at a later chance, unless its Expiry says otherwise.
- The prompt hides while the dialogue window or a battle is up and comes back afterwards with its remaining time.

### 11.4 Mandatory skits

A mandatory skit plays on its own at the first safe moment once it's ready, after a short beat (about half a second)
so it doesn't cut into the player's last step. No prompt and no key. It still respects the cooldown between skits,
except that a mandatory skit waiting its turn always goes before an optional one.

### 11.5 How a skit looks

A skit is its own presentation, not the normal window over the map:

- The field pauses and dims behind it, the way the Tales skits take over the screen.
- The participants' large busts (8.13) stand side by side across the screen. A skit can have anyone from two people
  to the whole party (3 to 6 is normal): the busts share the width, full size while they fit, smaller and
  overlapping a little when there are many. The one speaking is lit, stands a little forward and is drawn in front of
  anyone they overlap; everyone else is dimmed. A line's expression changes that character's bust, so the faces react
  as the talk goes.
- The text shows at the bottom on the dim strip (8.8's Dim background), with no window border, so every tag, pause
  and question from section 8 works unchanged. This is done with a new Dialogue block style, `Skit`, next to Window
  and Bubble.
- **The text moves on by itself.** Each page stays long enough to read (the same timing as `{auto}`) and then the
  next one follows, so a skit plays like a little scene. The confirm key still moves on sooner, and a question still
  waits for its answer (as does a `{wait}`).
- The skit opens with its title in a small banner (the same text as the prompt) and closes with a short fade back to
  the field.
- Line order decides the busts' order by default (the first speaker stands on the left). The skit can fix the order
  with `FixedOrder` (the owner, then `Participants` as listed), for a skit that wants Rusk and Tavren on opposite
  sides. This is a setting on the skit rather than on a block, so the busts never rearrange partway through.
- The backlog (8.9) works inside skits. A skip key ends a skit early, once it has been seen before, or always when the
  game's setting allows it. Skipping still marks it seen and still runs its actions (influence, switches), so the
  story stays consistent.

### 11.6 The skit log

Seen skits are added to the talk log (3.6) and can be replayed from a "Skits" page in the game's menu, when the game
turns that on. Replays are for watching only: they show the lines but don't run actions such as influence changes.

### 11.7 Settings

`Settings\Skits.data`. With no skits in the game, none of this shows.

| Property | Meaning |
|---|---|
| `Enabled` | Master switch. |
| `PromptKey` | The key that plays an offered skit. Default Q. |
| `SkipKey` | The key that skips a skit. Default Escape. |
| `Word` | The word on the prompt and the banner. Default "Skit". Kept here rather than on the Terms page, beside the other skit settings. |
| `PromptCorner` | Which corner the prompt shows in. |
| `PromptSeconds` | How long an optional prompt stays, when the skit doesn't set its own. |
| `CooldownSeconds` | The time between one skit ending (or its prompt going away) and the next prompt. |
| `NoSkitTag` | The location tag that keeps skits away. Default `no_skit`. |
| `AllowSkip` | Whether a skit can be skipped the first time it's seen. |
| `ShowLogMenu` | Whether the game's menu has the "Skits" replay page. |

### 11.8 Save data

Seen skits use `SeenConversations` and the talk log like any conversation. The save also keeps the cooldown
remaining, so loading a save doesn't fire a prompt straight away.

### 11.9 Built (step 5, 2026-12-04)

| Piece | Where | Does |
|---|---|---|
| `Conversation` skit fields | GameLibrary | `Mandatory`, `PromptTitle`, `Waits`, `FixedOrder`. |
| `DialogueStyle.Skit` | GameLibrary | The block style. The editor greys out Position, Background and Face Side for it, as for Bubble. |
| `SkitSettings` | GameLibrary | `Settings\Skits.data`, loaded by the game and the editor; a game without the file gets the defaults (prompt 10 seconds, cooldown 45). |
| `SkitService` | GameEngine | Offers and plays skits (11.2 to 11.4). The ready check is the talk board's `State` (Ready only), done twice a second. Called from the map's update, paused or not, so a playing skit runs on through the pause it makes. |
| `SkitPrompt` | GameEngine | The corner panel: the key in a gold box, the word and the title, sliding in from its side. |
| `SkitStage` | GameEngine | The stage (11.5): the dim, the busts sharing the width (each up to a quarter wider than its share, 340 px at most) and standing on the dim strip's top edge, the speaker lit (others at 45%), a little bigger, raised and moved to the front, the banner for about two seconds, and the fades. |
| `SkitStageView`, `SkitPromptView` | GameEngine | Their views, the stage under the dialogue window, the prompt over the influence notes. |
| `SkitCooldown` | Save | Seconds left, kept in `IGameStateService` and the save file. |

- **Every block of a playing skit** shows at the bottom on the dim strip with its busts on the stage, and moves on by
  itself, whatever its own style (a Bubble block too). A Skit block outside a skit shows as Window. The one answering a question doesn't get a
  bust of their own in a skit, since everyone is already on the stage.
- **The field stops** while a skit plays: the map's update counts it as paused, and the skit's actions run on their
  own page of the player's. Actions that need the field moving (movement routes, transfers, battles) don't belong in a
  skit; a Wait or a Save still works.
- **Skipping** (the skip key, when allowed, not while a question is being answered) closes the window and lets the
  rest of the skit run with every Dialogue block passing at once. A skipped question stores the answer the cursor
  would have started on: the `{default}` option, else the first option shown (0 when none shows), a Text question's
  starting text, and 0 for Number and Item. The skit is still marked seen and its actions still run.
- **Not built yet:** the Skits replay page (11.6) waits for the game menu, like `ShowTierInMenu`. Seen skits are
  already in the talk log it will read.
