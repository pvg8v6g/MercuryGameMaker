using System.Collections.ObjectModel;
using GameLibrary.Models.Items;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Json;
using GameMaker.UX.ViewModels.ItemsPage;
using GameMaker.UX.Resources;

namespace GameMaker.UX.ViewModels.IngredientsPage;

/// <summary>
/// The Ingredients page: a card saying what it is, over its price and menu category (see BasicItemPageViewModel). More
/// options get added when the cooking system is designed.
/// </summary>
public class IngredientsPageViewModel(IGameDataService gameDataService, IJsonService jsonService)
    : BasicItemPageViewModel<Ingredient>(gameDataService, jsonService)
{
    protected override ObservableCollection<Ingredient> EntityCollection => GameDataService.Ingredients;

    protected override string Kind => "An ingredient for cooking";

    protected override (string title, string glyph) Basics => ("Ingredient", EngineIcons.Ingredients);
}
