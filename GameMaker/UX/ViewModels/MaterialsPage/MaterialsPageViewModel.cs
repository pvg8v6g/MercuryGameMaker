using System.Collections.ObjectModel;
using GameLibrary.Models.Items;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Json;
using GameMaker.UX.ViewModels.ItemsPage;
using GameMaker.UX.Resources;

namespace GameMaker.UX.ViewModels.MaterialsPage;

/// <summary>
/// The Materials page: a card saying what it is, over its price and menu category (see BasicItemPageViewModel). More
/// options get added when the crafting system is designed.
/// </summary>
public class MaterialsPageViewModel(IGameDataService gameDataService, IJsonService jsonService) : BasicItemPageViewModel<Material>(gameDataService, jsonService)
{
    protected override ObservableCollection<Material> EntityCollection => GameDataService.Materials;

    protected override string Kind => "A crafting material or a valuable to sell";

    protected override (string title, string glyph) Basics => ("Material", EngineIcons.Materials);
}
