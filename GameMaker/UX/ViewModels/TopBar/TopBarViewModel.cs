using System.Collections.ObjectModel;
using GameLibrary.Commands;
using GameLibrary.Services.Graphics;
using GameLibrary.Utilities;
using GameMaker.Services.Dialogue;
using GameMaker.Services.Navigation;
using GameMaker.Tasks;
using GameMaker.UX.Components.EngineRadioIcon;

namespace GameMaker.UX.ViewModels.TopBar;

public class TopBarViewModel(
    IGraphicsService graphicsService,
    INavigationService navigationService,
    IDialogueRenameService dialogueRenameService) : BaseViewModel
{
    #region Properties

    public ObservableCollection<EngineRadioIconModel> EngineImages
    {
        get;
        private set => SetField(ref field, value);
    } = [];

    public EngineRadioIconModel? MediaImage
    {
        get;
        private set => SetField(ref field, value);
    }

    public EngineRadioIconModel? SaveImage
    {
        get;
        private set => SetField(ref field, value);
    }

    #endregion

    #region Actions

    protected override async Task LoadedAction()
    {
        MediaImage = new EngineRadioIconModel
        {
            CroppedImage = await graphicsService.GetEngineIcon(15),
            CommandIndex = "11",
            Tooltip = "Media"
        };

        SaveImage = new EngineRadioIconModel
        {
            CroppedImage = await graphicsService.GetEngineIcon(11),
            CommandIndex = "12",
            Tooltip = "Save"
        };

        EngineRadioIconModel[] buttonIcons =
        [
            new()
            {
                IsChecked = true,
                CommandIndex = "0",
                Tooltip = "Main"
            },
            new()
            {
                IsChecked = false,
                CommandIndex = "1",
                Tooltip = "Actors"
            },
            new()
            {
                IsChecked = false,
                CommandIndex = "2",
                Tooltip = "Disciplines"
            },
            new()
            {
                IsChecked = false,
                CommandIndex = "3",
                Tooltip = "Artes"
            },
            new()
            {
                IsChecked = false,
                CommandIndex = "4",
                Tooltip = "Items",
                MenuItems =
                [
                    new MenuItemModel { Header = "Consumables", CommandIndex = "4.1" },
                    new MenuItemModel { Header = "Ingredients", CommandIndex = "4.2" },
                    new MenuItemModel { Header = "Materials", CommandIndex = "4.3" },
                ]
            },
            new()
            {
                IsChecked = false,
                CommandIndex = "5",
                Tooltip = "Equipment"
            },
            new()
            {
                IsChecked = false,
                CommandIndex = "6",
                Tooltip = "Enemies"
            },
            new()
            {
                IsChecked = false,
                CommandIndex = "7",
                Tooltip = "Troops"
            },
            new()
            {
                IsChecked = false,
                CommandIndex = "8",
                Tooltip = "States"
            },
            new()
            {
                IsChecked = false,
                CommandIndex = "9",
                Tooltip = "Animations"
            },
            new()
            {
                IsChecked = false,
                CommandIndex = "13",
                Tooltip = "Props"
            },
            new()
            {
                IsChecked = false,
                CommandIndex = "14",
                Tooltip = "Conversations"
            },
            new()
            {
                IsChecked = false,
                CommandIndex = "10",
                Tooltip = "Settings",
                MenuItems =
                [
                    new MenuItemModel { Header = "Attributes", CommandIndex = "10.1" },
                    new MenuItemModel { Header = "Elements", CommandIndex = "10.2" },
                    new MenuItemModel { Header = "Growths", CommandIndex = "10.3" },
                    new MenuItemModel { Header = "Balloon Icons", CommandIndex = "10.4" },
                    new MenuItemModel { Header = "Common Entities", CommandIndex = "10.10" },
                    new MenuItemModel { Header = "System", CommandIndex = "10.7" },
                    new MenuItemModel { Header = "Terms", CommandIndex = "10.5" },
                    new MenuItemModel { Header = "Battle", CommandIndex = "10.8" },
                    new MenuItemModel { Header = "Dialogue", CommandIndex = "10.9" },
                    new MenuItemModel { Header = "Relationships", CommandIndex = "10.6" },
                ]
            }
        ];

        // the picture of each button in Icons.png, in button order (Props and Conversations were added later, their
        // pictures are 17 and 18)
        int[] iconIndices = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 17, 18, 10];
        var tasks = buttonIcons
            .Select(async (x, i) =>
            {
                x.CroppedImage = await graphicsService.GetEngineIcon(iconIndices[i]);
                return x;
            })
            .ToArray();

        EngineImages = [.. await Task.WhenAll(tasks)];
    }

    public RelayCommand<string> TopBarCommand => new(TopBarAction);

    private void TopBarAction(string index)
    {
        switch (index)
        {
            case "0": // main
                navigationService.NavigateTo<Views.MainPage.MainPage>();
                break;
            case "1":
                navigationService.NavigateTo<Views.ActorsPage.ActorsPage>();
                break;
            case "2": // disciplines
                navigationService.NavigateTo<Views.DisciplinesPage.DisciplinesPage>();
                break;
            case "3": // artes
                navigationService.NavigateTo<Views.ArtesPage.ArtesPage>();
                break;
            case "4": // items
            case "4.1": // consumables
                EngineImages.FirstOrDefault(x => x.CommandIndex == "4")?.IsChecked = true;
                navigationService.NavigateTo<Views.ItemsPage.ItemsPage>();
                break;
            case "4.2": // cooking ingredients
                EngineImages.FirstOrDefault(x => x.CommandIndex == "4")?.IsChecked = true;
                navigationService.NavigateTo<Views.IngredientsPage.IngredientsPage>();
                break;
            case "4.3": // crafting materials and valuables
                EngineImages.FirstOrDefault(x => x.CommandIndex == "4")?.IsChecked = true;
                navigationService.NavigateTo<Views.MaterialsPage.MaterialsPage>();
                break;
            case "5": // equipment
                navigationService.NavigateTo<Views.EquipmentPage.EquipmentPage>();
                break;
            case "6": // enemies
                navigationService.NavigateTo<Views.EnemiesPage.EnemiesPage>();
                break;
            case "7": // troops
                navigationService.NavigateTo<Views.TroopsPage.TroopsPage>();
                break;
            case "8": // states
                navigationService.NavigateTo<Views.StatesPage.StatesPage>();
                break;
            case "9": // animations
                navigationService.NavigateTo<Views.AnimationsPage.AnimationsPage>();
                break;
            case "13": // props
                navigationService.NavigateTo<Views.PropsPage.PropsPage>();
                break;
            case "14": // conversations
                navigationService.NavigateTo<Views.ConversationsPage.ConversationsPage>();
                break;
            case "10": // settings
            case "10.1": // attributes
                EngineImages.FirstOrDefault(x => x.CommandIndex == "10")?.IsChecked = true;
                navigationService.NavigateTo<Views.AttributesPage.AttributesPage>();
                break;
            case "10.2": // elements
                EngineImages.FirstOrDefault(x => x.CommandIndex == "10")?.IsChecked = true;
                navigationService.NavigateTo<Views.ElementsPage.ElementsPage>();
                break;
            case "10.3": // growths
                EngineImages.FirstOrDefault(x => x.CommandIndex == "10")?.IsChecked = true;
                navigationService.NavigateTo<Views.GrowthsPage.GrowthsPage>();
                break;
            case "10.4": // balloon icons
                EngineImages.FirstOrDefault(x => x.CommandIndex == "10")?.IsChecked = true;
                navigationService.NavigateTo<Views.BalloonIconsPage.BalloonIconsPage>();
                break;
            case "10.5": // terms
                EngineImages.FirstOrDefault(x => x.CommandIndex == "10")?.IsChecked = true;
                navigationService.NavigateTo<Views.TermsPage.TermsPage>();
                break;
            case "10.6": // relationships
                EngineImages.FirstOrDefault(x => x.CommandIndex == "10")?.IsChecked = true;
                navigationService.NavigateTo<Views.RelationshipsPage.RelationshipsPage>();
                break;
            case "10.7": // system
                EngineImages.FirstOrDefault(x => x.CommandIndex == "10")?.IsChecked = true;
                navigationService.NavigateTo<Views.SystemPage.SystemPage>();
                break;
            case "10.8": // battle
                EngineImages.FirstOrDefault(x => x.CommandIndex == "10")?.IsChecked = true;
                navigationService.NavigateTo<Views.BattleSettingsPage.BattleSettingsPage>();
                break;
            case "10.9": // dialogue
                EngineImages.FirstOrDefault(x => x.CommandIndex == "10")?.IsChecked = true;
                navigationService.NavigateTo<Views.DialogueSettingsPage.DialogueSettingsPage>();
                break;
            case "10.10": // common entities
                EngineImages.FirstOrDefault(x => x.CommandIndex == "10")?.IsChecked = true;
                navigationService.NavigateTo<Views.CommonEntitiesPage.CommonEntitiesPage>();
                break;
            case "11": // media
                navigationService.NavigateTo<Views.MediaPlayerPage.MediaPlayerPage>();
                break;
            case "12": // saving
                Save().Forget();
                break;
        }
    }

    // dialogue that still uses a renamed thing's old name is offered an update first
    private async Task Save()
    {
        await dialogueRenameService.OfferUpdates();
        await navigationService.ShowProgressPopup<SaveDataTask>("Saving Game Files");
    }

    #endregion
}
