using GameLibrary.Commands;

namespace GameMaker.UX.ViewModels.Popups.DialogueEditor;

/// <summary>
/// One thing the writing guide explains: an example as it's written, what it does, and whether it can be put into
/// the script with Insert. A block example (a whole line, a question) goes in as its own paragraph; any other goes in
/// at the caret.
/// </summary>
public sealed class DialogueHelpEntry(string example, string description, bool block, bool canInsert, Action<DialogueHelpEntry> insert)
{
    public string Example { get; } = example;

    public string Description { get; } = description;

    public bool Block { get; } = block;

    public bool HasExample => Example.Length > 0;

    public bool CanInsert { get; } = canInsert && example.Length > 0;

    public RelayCommand InsertCommand => field ??= new RelayCommand(() => insert(this));

    public bool Matches(string filter) =>
        Example.Contains(filter, StringComparison.OrdinalIgnoreCase) || Description.Contains(filter, StringComparison.OrdinalIgnoreCase);
}

/// <summary>A part of the writing guide: a title, a few sentences about it, and its entries.</summary>
public sealed class DialogueHelpSection(string title, string intro, IReadOnlyList<DialogueHelpEntry> entries)
{
    public string Title { get; } = title;

    public string Intro { get; } = intro;

    public bool HasIntro => Intro.Length > 0;

    public IReadOnlyList<DialogueHelpEntry> Entries { get; } = entries;

    /// <summary>This section cut down to the entries that match, or null when nothing in it does.</summary>
    public DialogueHelpSection? Filter(string filter)
    {
        if (string.IsNullOrWhiteSpace(filter)) return this;
        if (Title.Contains(filter, StringComparison.OrdinalIgnoreCase)) return this;

        var entries = Entries.Where(x => x.Matches(filter)).ToList();
        return entries.Count == 0 ? null : new DialogueHelpSection(Title, string.Empty, entries);
    }
}

/// <summary>
/// The Dialogue editor's writing guide: everything a block's markdown can hold (DialogueSystem.md section 8), written
/// for someone opening the editor for the first time.
/// </summary>
public static class DialogueHelp
{
    public static IReadOnlyList<DialogueHelpSection> Build(Action<DialogueHelpEntry> insert)
    {
        // an entry that goes in as its own paragraph, one that goes in at the caret, and one that only explains
        DialogueHelpEntry Block(string example, string description) => new(example, description, true, true, insert);
        DialogueHelpEntry Inline(string example, string description) => new(example, description, false, true, insert);
        DialogueHelpEntry Note(string example, string description) => new(example, description, false, false, insert);

        return
        [
            new DialogueHelpSection(
                "Getting started",
                "A Dialogue block holds a whole exchange: every line two or more characters say to each other, and a question for the " +
                "player at the end if you want one. You write it on the left like a play script, and the picture on the right shows " +
                "exactly what the player will see. The preview follows your cursor, so it always shows the box you're writing.",
                [
                    Block("**Rusk** *(eyeroll)*: You said it was a *small* cave.\n\n" +
                          "**Tavren**: It looked small from outside.\n\n" +
                          "The torches gutter. Something below shifts its weight.\n\n" +
                          "**Rusk**: So. Do we go down, or not?",
                          "A short scene to start from. Press Insert to put it in the script, then click through it in the preview."),
                    Note("**  *(  {  `",
                         "These four keys open suggestions as you type. ** lists your actors, *( lists the speaker's faces with a " +
                         "picture of each, { lists the values and tags you can print, and ` after a question lists the variables " +
                         "already used in the game. Use the arrow keys and Enter or Tab to pick one, or Escape to close the list."),
                    Note("Warnings",
                         "Anything the editor doesn't understand, such as a misspelt name, a face that doesn't exist or a tag " +
                         "with no closing brace, is listed under the script. Click a warning to jump to its line."),
                    Note("Ctrl+Z  Ctrl+Y",
                         "Undo and redo. Done keeps your changes and Cancel throws them away."),
                    Note("What goes elsewhere",
                         "The script only holds what's said. Anything that changes the game, such as giving an item, setting a " +
                         "switch, changing influence or moving the player, is an action placed before or after this block in " +
                         "the page's action list.")
                ]),

            new DialogueHelpSection(
                "Lines and speakers",
                "Each paragraph is one box on screen. Start it with the speaker's name in bold and a colon. If the name " +
                "matches an actor, their current name and face are shown.",
                [
                    Block("**Rusk**: Morning.", "A line spoken with the actor's default face, which is the first face on their list."),
                    Block("**Rusk** *(eyeroll)*: Morning.", "A line with a chosen face. The name in brackets is one of the face names set on the actor's Dialogue tab."),
                    Block("**Rusk** *(4)*: Morning.", "Picks the face by its number on the actor's list instead of its name."),
                    Block("Rusk (eyeroll): Morning.", "A quicker way to type the same line. It means exactly the same thing."),
                    Block("**Rusk** *(eyeroll, right)*: Morning.", "Shows this line's face on the right side of the window instead of the left."),
                    Block("**Rusk** *(no face)*: Morning.", "Shows the name with no picture."),
                    Block("**Harbour Guard**: Move along.",
                          "A speaker who isn't an actor. On an entity's page the line uses that page's face; anywhere else it shows no face."),
                    Block("**{actor:3}**: Morning.", "Picks the actor by their database Id, so the line keeps working if the actor is renamed."),
                    Block("The wind picks up over the harbour.", "A paragraph with no speaker is narration: it shows in the window with no name and no face.")
                ]),

            new DialogueHelpSection(
                "Boxes and pacing",
                "You never have to count letters. A paragraph that's too long for the window carries on into the next box by itself.",
                [
                    Note("(a blank line)", "Ends the box. The next paragraph starts a new one."),
                    Note("(a line break)", "A new line inside the same box, for a list or a poem."),
                    Block("---", "A beat: the window closes for a moment and opens again, for a pause in the scene."),
                    Inline("{pause}", "Stops typing for a quarter of a second."),
                    Inline("{pause:1.5}", "Stops typing for that many seconds."),
                    Inline("{wait}", "Stops until the player presses a key, then carries on in the same box."),
                    Inline("{face:happy}", "Changes the speaker's face at this point in the line, while it's still typing. Use a face name or its number, or {face:none} to hide the picture. The next paragraph starts with its own face again."),
                    Inline("{auto}", "The box moves on by itself once the player has had time to read it."),
                    Inline("{slow}text{/slow}", "Types this part more slowly, for a dramatic line."),
                    Inline("{fast}text{/fast}", "Types this part faster, for a rushed line.")
                ]),

            new DialogueHelpSection(
                "Styling text",
                string.Empty,
                [
                    Inline("*italic*", "Italic text."),
                    Inline("**bold**", "Bold text. Bold at the very start of a paragraph is the speaker's name; anywhere else it's just bold."),
                    Inline("==Cortel==", "Highlights a word in the game's highlight colour, for key names and places. The colour is set on the Dialogue page."),
                    Inline("{color:gold}text{/color}", "Colours a part of the text. Use one of the named colours from the Dialogue page, or a hex value such as {color:#E0605A}."),
                    Inline("{big}text{/big}", "Bigger text, for shouting."),
                    Inline("{small}text{/small}", "Smaller text, for muttering."),
                    Inline("\\*", "A backslash before a symbol prints it as it is, so \\* shows an asterisk instead of starting italics.")
                ]),

            new DialogueHelpSection(
                "Notes for the writer",
                "These are for you and anyone else editing the game. The player never sees them.",
                [
                    Block("> Rusk should sound tired here.", "A line that starts with > is a note."),
                    Block("*Rusk turns away.*", "A whole paragraph in italics is a stage direction. Make it happen with actions around the block.")
                ]),

            new DialogueHelpSection(
                "Printing values",
                "Anything in braces is replaced by a value from the game when the line is shown. A name can always be swapped " +
                "for the database Id, which keeps working if the thing is renamed. A misspelt name shows in red in the " +
                "preview and prints nothing in the game.",
                [
                    Inline("{Rusk}", "The actor's current name, after any renames. The same as {actor:Rusk}."),
                    Inline("{Tavren.nickname}", "The actor's nickname from the Actors page, such as Tav. It's their name when they have no nickname, or were renamed in the game. {leader.nickname} and {party:2.nickname} work too."),
                    Inline("{actor:Rusk.level}", "Something about an actor: .nickname, .level, .class, .life, .maxlife, .mana, .maxmana, .exp, or any attribute by name such as .power."),
                    Inline("{leader}", "The party leader's name. {party:2} is whoever is second in the active party."),
                    Inline("{var:chapter}", "A variable's value."),
                    Inline("{var:nickname|stranger}", "A variable's value, or the word after | when the variable is empty."),
                    Inline("{switch:gate_open|open|shut}", "A switch as words: the first word when it's on, the second when it's off. Without them it prints on or off."),
                    Inline("{item:Potion}", "An item's name with its icon. Works for consumables, ingredients, materials and equipment."),
                    Inline("{item:Potion.count}", "How many of that item the party carries."),
                    Inline("{received}", "Everything the page's Change Items gave, each with its icon and its own \"a\" or amount: a Cherry Gel, a Rope and 2 Healing Herbs. One line works for every chest, so write You got {received}! without an \"a\". {received.amount} is how many were given in all, {received.count} how many of them the party carries now."),
                    Inline("{item:{var:picked}}", "Tags can go inside tags. This prints the item whose Id the variable holds, such as one picked with **Item:**."),
                    Inline("{money} {currency}", "The party's money, and the money's name from the Terms page."),
                    Inline("{arte:Fireball}", "An arte's name with its icon. {state:...}, {enemy:...} and {class:...} work the same way."),
                    Inline("{map}", "The current map's name."),
                    Inline("{influence:Rusk}", "How much influence you have with an actor. {tier:Rusk} prints their tier name instead. Both need the influence module.")
                ]),

            new DialogueHelpSection(
                "Asking the player",
                "A question goes at the end of the block, after the last line. The last box stays on screen while the player " +
                "answers, and the answer is stored in the variable named between the backticks. To act on it, add a Switch " +
                "action after this block: its \"Add cases from choice\" button makes one case for each option.",
                [
                    Block("**Choose:** `cave_choice`\n- We go now.\n- Not yet.\n- Ask about the noise.",
                          "The player picks one option. The variable gets the option's number: 1 for the first, 2 for the second, and so on."),
                    Inline("{if seen_noise}",
                           "Put at the end of an option, it only shows the option while the switch is on. {if not seen_noise} does the reverse, " +
                           "and comparisons work too: {if var:chapter >= 5}, {if item:Rope.count > 0}, {if influence:Rusk >= 40}."),
                    Inline("{if seen_noise, grey}", "Shows the option greyed out instead of hiding it, so the player sees what they can't pick yet."),
                    Inline("{default}", "Put on an option, the cursor starts there instead of on the first option."),
                    Note("Option numbers",
                         "Options keep the number of the place they're written in, even when one above them is hidden, so the Switch after the block never shifts."),
                    Inline(" | cancel", "Put after the variable, it lets Escape cancel the question. A cancelled question stores 0."),
                    Inline(" | Tavren (sheepish)",
                           "Put after the variable, it chooses who answers and with which face. They stand across from the last speaker so the answer reads as a reply. " +
                           "Without it the party leader answers with their default face."),
                    Inline(" | no face", "Put after the variable, nobody stands beside the options."),
                    Block("**Number:** `bet` | 3 digits", "The player enters a number one digit at a time. The variable gets the number."),
                    Block("**Text:** `nickname` | 12 letters | starts {leader}", "The player types some text, such as a name. starts fills in text to begin with. The variable gets what they typed."),
                    Block("**Item:** `picked` | consumables",
                          "The player picks something the party carries. consumables, ingredients, materials or equipment limits the list. The variable gets the item's Id, or 0 if cancelled.")
                ]),

            new DialogueHelpSection(
                "Block settings",
                "The four boxes above the script change how the whole block looks.",
                [
                    Note("Position", "Where the window sits: at the bottom of the screen, the middle or the top."),
                    Note("Background", "Window is the normal panel. Dim is a dark strip, for a scene playing over the map. None shows the text alone, for narration over a black screen."),
                    Note("Face Side", "Which side faces stand on. Alternate swaps sides each time the speaker changes, so a back-and-forth reads like a conversation."),
                    Note("Style", "Window shows the lines in the dialogue window. Bubble shows them as speech bubbles over the speaker's head (see Speech bubbles below).")
                ]),

            new DialogueHelpSection(
                "Speech bubbles",
                "Set Style to Bubble for short remarks over people's heads, such as townspeople chatting or a party member " +
                "commenting as you walk. Each line types out, stays long enough to read, fades, and the next line follows.",
                [
                    Note("Who it's over",
                         "The party leader's lines show over the player. Everyone else's show over the entity whose page it is, so a " +
                         "townsperson's page puts the bubbles over that townsperson."),
                    Note("Names",
                         "A line spoken by an actor shows their name small in gold above the text. Anyone else (a Harbour Guard) shows " +
                         "just the line, since the sprite is right there."),
                    Note("Wait until the last bubble has faded",
                         "When ticked, the page waits for the bubbles before its next action. Untick it and the page carries on at once, " +
                         "so the player can keep walking while people talk."),
                    Note("Keep them short",
                         "A bubble is about 300 pixels wide and holds up to three lines. A longer line carries on in the next bubble."),
                    Note("No questions", "Bubbles can't ask the player anything. Use the Window style for a block that asks a question."),
                    Note("The dialogue window", "Bubbles hide while the dialogue window is open, and carry on once it closes.")
                ]),

            new DialogueHelpSection(
                "The preview and test values",
                string.Empty,
                [
                    Note("Stepping through", "Click the picture or press Enter to move on, just like in the game. Questions can be answered with the arrow keys and Enter."),
                    Note("Test values",
                         "Lines often depend on the game's state, such as a variable, a switch, the party's money, a renamed actor or influence. " +
                         "Set them under the preview to check every version of a line. They only affect the preview and are never saved.")
                ])
        ];
    }
}
