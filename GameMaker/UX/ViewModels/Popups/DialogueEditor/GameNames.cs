using System.Text.RegularExpressions;
using GameLibrary.Models.Actions;
using GameLibrary.Models.Conditions;
using GameLibrary.Services.GameData;

namespace GameMaker.UX.ViewModels.Popups.DialogueEditor;

/// <summary>
/// The variable and switch names already used anywhere in the game's maps (page conditions, Set Switch / Variable,
/// If, Switch and the questions in Dialogue blocks), for the editors to offer.
/// </summary>
public static partial class GameNames
{
    [GeneratedRegex(@"^\s*\*\*(?:Choose|Number|Text|Item):\*\*\s*`(?<name>[^`]+)`", RegexOptions.Multiline)]
    private static partial Regex QuestionVariable();

    public static string[] Variables(IGameDataService gameDataService)
    {
        var (variables, _) = Scan(gameDataService);
        return variables;
    }

    public static string[] Switches(IGameDataService gameDataService)
    {
        var (_, switches) = Scan(gameDataService);
        return switches;
    }

    private static (string[] Variables, string[] Switches) Scan(IGameDataService gameDataService)
    {
        HashSet<string> variables = new(StringComparer.OrdinalIgnoreCase);
        HashSet<string> switches = new(StringComparer.OrdinalIgnoreCase);

        foreach (var page in gameDataService.GameMaps.SelectMany(x => x.Entities).SelectMany(x => x.Pages))
        {
            foreach (var condition in page.Conditions)
            {
                switch (condition)
                {
                    case VariableCondition { VariableName: { Length: > 0 } name }:
                        variables.Add(name);
                        break;
                    case SwitchCondition { SwitchName: { Length: > 0 } name }:
                        switches.Add(name);
                        break;
                }
            }

            foreach (var action in PageActions.All(page.Actions))
            {
                switch (action)
                {
                    case FlowAction flow:
                        if (flow.VariableName is { Length: > 0 } variable) variables.Add(variable);
                        if (flow.SwitchName is { Length: > 0 } @switch) switches.Add(@switch);
                        break;
                    case BranchAction branch:
                        if (branch.VariableConditionName is { Length: > 0 } branchVariable) variables.Add(branchVariable);
                        if (branch.SwitchConditionName is { Length: > 0 } branchSwitch) switches.Add(branchSwitch);
                        break;
                    case SwitchAction { Variable: { Length: > 0 } switchVariable }:
                        variables.Add(switchVariable);
                        break;
                    case DialogueAction dialogue:
                        foreach (Match match in QuestionVariable().Matches(dialogue.Script)) variables.Add(match.Groups["name"].Value.Trim());
                        break;
                }
            }
        }

        return ([.. variables.Order(StringComparer.OrdinalIgnoreCase)], [.. switches.Order(StringComparer.OrdinalIgnoreCase)]);
    }
}
