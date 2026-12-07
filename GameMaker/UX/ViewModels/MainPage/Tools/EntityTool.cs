using GameLibrary.Utilities;
using Windows.Foundation;
using GameLibrary.Models;
using GameLibrary.Models.Modules;
using GameLibrary.Services.GameData;
using GameLibrary.Services.Graphics;
using GameLibrary.Services.Json;
using GameLibrary.Services.Location;
using GameLibrary.Utilities.Calculations;
using GameMaker.Services.Maps;
using GameMaker.Services.Navigation;
using GameMaker.UX.Models.MainPage;
using GameMaker.UX.Utilities;
using GameMaker.UX.ViewModels.Popups.EntityEditor;
using MercuryLibrary.WinUI3Components;
using Page = GameLibrary.Models.Page;

namespace GameMaker.UX.ViewModels.MainPage.Tools;

/// <summary>
/// Entities mode: click an entity to select it, drag to move it (tile by tile, or by character steps with Snap to tile
/// off), double-click a tile to add one or an entity to edit it.
/// </summary>
public partial class EntityTool(
    MainPageViewModel editor,
    IGameDataService gameDataService,
    IJsonService jsonService,
    IGraphicsService graphicsService,
    ILocationService locationService,
    INavigationService navigationService,
    IMapEditService mapEditService) : PropertyChangedUpdater, IMapTool
{
    #region Fields

    private MapEntityModel? _drag;
    private Point _dragOffset;

    // where the press would put it: it stays where it is (on the grid or not) until the cursor reaches another spot,
    // so a click or double click never snaps it
    private Point? _pressTarget;
    private Entity? _copied;

    #endregion

    #region Properties

    // on: entities stand on whole tiles. Off: they move by character steps (the grid / Division, 4 px), for things that
    // sit between tiles like a floorboard or a chest against a piece of furniture
    public bool SnapToTile
    {
        get;
        set
        {
            SetField(ref field, value);
            editor.OnSnapSizeChanged();
        }
    } = true;

    public int SnapSize => SnapToTile ? editor.TileSize : gameDataService.StepSize;

    public bool CanPaste => _copied is not null;

    #endregion

    #region Input

    public void Pressed(Point world, bool leftButton)
    {
        var entity = editor.Entities.LastOrDefault(x => x.Contains(world.X, world.Y));
        editor.Select(entity);
        if (!leftButton || entity is null) return;

        _drag = entity;
        _dragOffset = new Point(world.X - entity.X, world.Y - entity.Y);
        _pressTarget = DragTarget(world);
    }

    public void Moved(Point world, bool inside)
    {
        if (_drag is null) return;

        var target = DragTarget(world);
        if (_pressTarget is { } pressed)
        {
            if ((int) pressed.X == (int) target.X && (int) pressed.Y == (int) target.Y) return;
            _pressTarget = null;
        }

        if ((int) _drag.X == (int) target.X && (int) _drag.Y == (int) target.Y) return;

        _drag.MoveTo(target.X, target.Y);
        if (_drag.Picture is not { } picture || _drag.Sprite?.Rect is not { } rect) return;
        var (x, y) = MapSceneBuilder.EntitySpritePosition(_drag, rect, editor.TileSize);
        editor.Scene.Move(picture, x, y, editor.Camera);
    }

    // tile snapping puts it on the tile under the cursor; step snapping keeps the spot it was grabbed by under the
    // cursor. Both are whole map pixels on the grid, compared as ints, so the checks are exact
    private Point DragTarget(Point world) => SnapToTile
        ? Tile(world)
        : EditorGrid.ToStep(new Point(world.X - _dragOffset.X, world.Y - _dragOffset.Y), gameDataService.StepSize,
            Math.Max(0, editor.MapPixelWidth - editor.TileSize), Math.Max(0, editor.MapPixelHeight - editor.TileSize));

    // re-sorts so the moved entity draws in front of/behind its new neighbours
    public void Released()
    {
        if (_drag is null) return;
        _drag = null;
        _pressTarget = null;
        editor.RebuildScene();
    }

    public string CursorText(Point world)
    {
        var tile = Tile(world);
        return $"Tile {(int) (tile.X / editor.TileSize)}, {(int) (tile.Y / editor.TileSize)}  ({(int) tile.X}, {(int) tile.Y} px)";
    }

    // a new entity on an empty tile, the editor for an entity
    public async Task DoubleTapped(Point world)
    {
        var entity = editor.Entities.LastOrDefault(x => x.Contains(world.X, world.Y));
        if (entity is null)
        {
            await NewEntity(Tile(world));
            return;
        }

        editor.Select(entity);
        await EditSelected();
    }

    #endregion

    #region Editing

    public async Task NewEntity(Point tile)
    {
        if (!editor.IsMapSelected || editor.SelectedMap is not { } map) return;

        var id = Calculations.GetNextId([.. map.Entities.Select(x => x.Id)]);
        var entity = new Entity { Id = id, Name = $"Entity {id:000}", MapId = map.Guid };
        var page = new Page { Id = 1, Name = "Page 1", EntityId = entity.Guid };
        page.Modules.Add(new PositionModule { X = tile.X, Y = tile.Y });
        entity.Pages.Add(page);
        map.Entities.Add(entity);

        var model = new MapEntityModel(entity, editor.TileSize);
        editor.Entities.Add(model);
        editor.Select(model);
        await EditSelected();
    }

    // a copy of a common entity (a door, a chest, or one saved earlier) on the tile, then its editor to finish it off
    // (its picture, where a door leads)
    public async Task NewCommonEntity(Entity template, Point tile)
    {
        if (!editor.IsMapSelected || editor.SelectedMap is not { } map) return;
        if (jsonService.Clone(template) is not { } clone) return;

        mapEditService.ReassignGuids(clone, map.Guid);
        clone.Id = Calculations.GetNextId([.. map.Entities.Select(x => x.Id)]);
        map.Entities.Add(clone);

        var model = new MapEntityModel(clone, editor.TileSize);
        model.MoveTo(tile.X, tile.Y);
        editor.Entities.Add(model);
        editor.Select(model);
        await EditSelected();
    }

    // the selected entity becomes a common entity, made again from the right-click menu on any map. Saving one with the
    // name of a saved one replaces it
    public bool SaveAsCommonEntity()
    {
        if (editor.SelectedEntity is not { } selected || jsonService.Clone(selected.Entity) is not { } common) return false;

        mapEditService.ReassignGuids(common, Guid.Empty);
        if (gameDataService.CommonEntities.FirstOrDefault(x => x.Name == common.Name) is { } same)
        {
            gameDataService.CommonEntities.Remove(same);
        }

        common.Id = Calculations.GetNextId([.. gameDataService.CommonEntities.Select(x => x.Id)]);
        gameDataService.CommonEntities.Add(common);
        return true;
    }

    public async Task EditSelected()
    {
        if (editor.SelectedEntity is not { } model) return;

        var viewModel = new EntityEditorViewModel(model.Entity, gameDataService, jsonService, graphicsService, locationService, navigationService);
        await navigationService.ShowEntityEditorPopup(viewModel);

        model.Refresh();
        await LoadSprite(model);
        editor.RebuildScene();
    }

    public bool Delete()
    {
        if (editor.SelectedMap is not { } map || editor.SelectedEntity is not { } entity) return false;

        map.Entities.Remove(entity.Entity);
        editor.Entities.Remove(entity);
        editor.Select(null);
        editor.RebuildScene();
        return true;
    }

    public bool Copy()
    {
        if (editor.SelectedEntity is not { } entity) return false;
        _copied = entity.Entity;
        return true;
    }

    // the copy lands on the tile under the cursor
    public bool Paste(Point world)
    {
        if (!editor.IsMapSelected || editor.SelectedMap is not { } map || _copied is null) return false;
        if (jsonService.Clone(_copied) is not { } clone) return false;

        mapEditService.ReassignGuids(clone, map.Guid);
        clone.Id = Calculations.GetNextId([.. map.Entities.Select(x => x.Id)]);
        map.Entities.Add(clone);

        var tile = Tile(world);
        var model = new MapEntityModel(clone, editor.TileSize);
        model.MoveTo(tile.X, tile.Y);
        editor.Entities.Add(model);
        editor.Select(model);
        LoadSprites().Forget();
        return true;
    }

    // a tile at a time when snapping to tiles, otherwise a character step (big: a whole tile)
    public void Nudge(int dx, int dy, bool big)
    {
        if (editor.SelectedEntity is not { } entity) return;

        var step = SnapToTile || big ? editor.TileSize : gameDataService.StepSize;
        var x = Math.Clamp(entity.X + dx * step, 0, Math.Max(0, editor.MapPixelWidth - editor.TileSize));
        var y = Math.Clamp(entity.Y + dy * step, 0, Math.Max(0, editor.MapPixelHeight - editor.TileSize));
        entity.MoveTo(x, y);
        editor.RebuildScene();
    }

    #endregion

    #region Sprites

    // the character sheet of every entity on the map, then the scene again
    public async Task LoadSprites()
    {
        var map = editor.SelectedMap;
        await Task.WhenAll(editor.Entities.ToArray().Select(LoadSprite));

        // the user may have picked another map while the sprites loaded
        if (Equals(map, editor.SelectedMap)) editor.RebuildScene();
    }

    private async Task LoadSprite(MapEntityModel entity)
    {
        if (entity.CharacterImage is not { ImageName: { } imageName } image)
        {
            entity.Sprite = null;
            return;
        }

        try
        {
            entity.Sprite = await graphicsService.GetCharacter(imageName, image.Index, entity.Direction);
        }
        catch
        {
            // a missing or broken character sheet falls back to the overlay marker
            entity.Sprite = null;
        }
    }

    #endregion

    #region Private Methods

    private Point Tile(Point world) => EditorGrid.ToCell(world, editor.TileSize, editor.MapPixelWidth, editor.MapPixelHeight);

    #endregion
}
