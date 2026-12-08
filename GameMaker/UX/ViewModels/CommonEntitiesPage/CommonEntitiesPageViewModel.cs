using System.Collections.ObjectModel;
using GameLibrary.Models;
using GameLibrary.Models.Modules;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Services.Json;
using GameLibrary.Services.Location;
using GameLibrary.Utilities.Calculations;
using GameLibrary.Utilities.ComponentModels;
using GameMaker.Services.Maps;
using GameMaker.Services.Navigation;
using GameMaker.UX.ViewModels.Popups.EntityEditor;
using Page = GameLibrary.Models.Page;

namespace GameMaker.UX.ViewModels.CommonEntitiesPage;

/// <summary>
/// The Common Entities page: the entities made again and again (a door, a chest, stairs), listed on the left and built
/// with the entity editor on the right. Every one here is in the map's right-click New Common Entity menu, which places a
/// copy on the tile.
/// </summary>
public partial class CommonEntitiesPageViewModel(
    IGameDataService gameDataService,
    IJsonService jsonService,
    IGraphicsService graphicsService,
    ILocationService locationService,
    INavigationService navigationService,
    IMapEditService mapEditService) : BaseViewModel<Entity>(jsonService)
{
    #region Properties

    public IGameDataService GameDataService => gameDataService;

    protected override ObservableCollection<Entity> EntityCollection => gameDataService.CommonEntities;

    // the editor for the picked entity, a new one each pick
    public EntityEditorViewModel? Editor
    {
        get;
        private set => SetField(ref field, value);
    }

    // the same editor as a list of at most one, so each pick gets a new editor view: one view handed another entity's
    // editor would have its drop downs cleared by their new lists and write those blanks into the entity
    public ObservableCollection<EntityEditorViewModel> Editors { get; } = [];

    #endregion

    #region Actions

    protected override Task OnSelectedIndexChanged(int index)
    {
        Editor = SelectedEntity is { } entity
            ? new EntityEditorViewModel(entity, gameDataService, JsonService, graphicsService, locationService, navigationService, "Common Entity")
            : null;
        Editors.Clear();
        if (Editor is not null) Editors.Add(Editor);
        return Task.CompletedTask;
    }

    // a blank entity with one page, like a new entity on a map
    protected override void NewEntity(string? newEntityName = null)
    {
        var id = Calculations.GetNextId([.. EntityCollection.Select(x => x.Id)]);
        var entity = new Entity { Id = id, Name = newEntityName ?? "New Common Entity" };
        var page = new Page { Id = 1, Name = "Page 1", EntityId = entity.Guid };
        page.Modules.Add(new PositionModule());
        entity.Pages.Add(page);

        SelectedIndex = EntityCollection.AddSorted(entity, x => x.Id);
    }

    // the pages of a pasted copy belong to the copy, not the one it was copied from
    protected override void PasteEntity()
    {
        if (CopiedModel is null || JsonService.Clone(CopiedModel) is not { } clone) return;

        mapEditService.ReassignGuids(clone, Guid.Empty);
        clone.Id = Calculations.GetNextId([.. EntityCollection.Select(x => x.Id)]);
        SelectedIndex = EntityCollection.AddSorted(clone, x => x.Id);
    }

    #endregion
}
