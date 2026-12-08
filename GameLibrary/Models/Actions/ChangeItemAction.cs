using MercuryLibrary.Extensions;

namespace GameLibrary.Models.Actions;

public partial class ChangeItemAction : PageAction
{
    public Guid? ItemId
    {
        get;
        set => SetField(ref field, value);
    }

    public string? ItemName
    {
        get;
        set => SetField(ref field, value);
    }

    public int Amount
    {
        get;
        set => SetField(ref field, value);
    }

    // the item's icon pops up out of the page's entity (a chest) when it's given
    public bool ShowPopup
    {
        get;
        set => SetField(ref field, value);
    }

    // the page holds until the popup has gone
    public bool WaitForCompletion
    {
        get;
        set => SetField(ref field, value);
    }

    public override string ToString()
    {
        var result = "Change Item";
        if (!ItemName.IsNullOrEmpty()) result += $" {ItemName}";
        result += $": {Amount:+#;-#;0}";
        if (ShowPopup) result += WaitForCompletion ? " (pop out, wait)" : " (pop out)";
        return result;
    }
}
