namespace GameLibrary.Dialogue;

public enum DialogueQuestionKind
{
    // **Choose:** pick one option, stores its number (0 when cancelled)
    Choose,

    // **Number:** enter a number digit by digit
    Number,

    // **Text:** type text, such as a name
    Text,

    // **Item:** pick something the party carries, stores its database Id (0 when cancelled)
    Item
}

// what an Item question lists (· consumables), All when it's left out
public enum DialogueItemFilter
{
    All,
    Consumables,
    Ingredients,
    Materials,
    Equipment
}

/// <summary>The question at the end of a block (DialogueSystem.md 8.6). The last box stays on screen while it's answered.</summary>
public sealed class DialogueQuestion(DialogueQuestionKind kind, int line)
{
    public DialogueQuestionKind Kind => kind;

    public int Line => line;

    // the variable the answer goes into (`cave_choice`)
    public string? Variable { get; set; }

    // | cancel: Escape cancels the question
    public bool CanCancel { get; set; }

    // | Tavren (sheepish): who answers, their bust standing across from the last speaker while the player picks.
    // Left out, the party leader answers with their default face
    public DialogueSpeaker? Chooser { get; set; }

    // | no face: nobody's bust shows for the answer
    public bool NoChooser { get; set; }

    // Number: | 3 digits
    public int Digits { get; set; } = 1;

    // Text: | 12 letters
    public int Letters { get; set; } = 12;

    // Text: | starts {actor:Tavren}, the text filled in to begin with
    public List<DialogueRun> StartsWith { get; } = [];

    // Item: | consumables (or ingredients, materials, equipment)
    public DialogueItemFilter ItemFilter { get; set; }

    // Choose: the options in the order they're written
    public List<DialogueOption> Options { get; } = [];
}

/// <summary>
/// One option of a Choose. Number is its place in the markdown (1 for the first), not its place on screen, so hiding
/// an option never shifts the numbers a Switch matches.
/// </summary>
public sealed class DialogueOption(int number, int line)
{
    public int Number => number;

    public int Line => line;

    public List<DialogueRun> Runs { get; } = [];

    // the option's words without styling or tags, for Switch case labels
    public string Label { get; set; } = string.Empty;

    // {if ...}: only shown when it passes
    public DialogueCondition? Condition { get; set; }

    // {if ..., grey}: shown greyed out instead of hidden when it fails
    public bool Grey { get; set; }

    // {default}: the cursor starts here
    public bool IsDefault { get; set; }
}
