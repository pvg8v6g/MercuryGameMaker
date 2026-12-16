using GameLibrary.Utilities;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Storage;
using System.Windows.Input;
using GameLibrary.Enumerations;
using GameLibrary.Models.Media;
using GameLibrary.Services.Graphics;
using GameLibrary.Utilities.ComponentModels;
using GameMaker.AppMain;
using MercuryLibrary.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;

// ReSharper disable PossibleLossOfFraction

namespace GameMaker.UX.Components.ImageChooser;

public partial class ImageChooser
{
    public static readonly DependencyProperty FolderPathProperty = DependencyProperty.Register(
        nameof(FolderPath), typeof(string), typeof(ImageChooser), new PropertyMetadata(string.Empty, OnFolderPathChanged));

    public static readonly DependencyProperty FileNameProperty = DependencyProperty.Register(
        nameof(FileName), typeof(string), typeof(ImageChooser), new PropertyMetadata(null, OnFileNameChanged));

    public static readonly DependencyProperty IndexProperty = DependencyProperty.Register(
        nameof(Index), typeof(int?), typeof(ImageChooser), new PropertyMetadata(null, OnIndexChanged));

    public static readonly DependencyProperty ShowGridProperty = DependencyProperty.Register(
        nameof(ShowGrid), typeof(bool), typeof(ImageChooser), new PropertyMetadata(true, OnShowGridChanged));

    public static readonly DependencyProperty OnImageChangedCommandProperty = DependencyProperty.Register(
        nameof(OnImageChangedCommand), typeof(ICommand), typeof(ImageChooser), new PropertyMetadata(null));

    public static readonly DependencyProperty ChooserWidthProperty = DependencyProperty.Register(
        nameof(ChooserWidth), typeof(double), typeof(ImageChooser), new PropertyMetadata(48.0));

    public static readonly DependencyProperty ChooserHeightProperty = DependencyProperty.Register(
        nameof(ChooserHeight), typeof(double), typeof(ImageChooser), new PropertyMetadata(48.0));

    private static void OnFolderPathChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ImageChooser control) control.LoadFiles();
    }

    private static void OnFileNameChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ImageChooser control) control.UpdateCroppedImage().Forget();
    }

    private static void OnIndexChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ImageChooser control) control.UpdateCroppedImage().Forget();
    }

    private static void OnShowGridChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ImageChooser control) control.UpdateCroppedImage().Forget();
    }

    public string FolderPath
    {
        get => (string) GetValue(FolderPathProperty);
        set => SetValue(FolderPathProperty, value);
    }

    public string? FileName
    {
        get => (string?) GetValue(FileNameProperty);
        set => SetValue(FileNameProperty, value);
    }

    public int? Index
    {
        get => (int?) GetValue(IndexProperty);
        set => SetValue(IndexProperty, value);
    }

    public bool ShowGrid
    {
        get => (bool) GetValue(ShowGridProperty);
        set => SetValue(ShowGridProperty, value);
    }

    public ICommand? OnImageChangedCommand
    {
        get => (ICommand?) GetValue(OnImageChangedCommandProperty);
        set => SetValue(OnImageChangedCommandProperty, value);
    }

    public double ChooserWidth
    {
        get => (double) GetValue(ChooserWidthProperty);
        set => SetValue(ChooserWidthProperty, value);
    }

    public double ChooserHeight
    {
        get => (double) GetValue(ChooserHeightProperty);
        set => SetValue(ChooserHeightProperty, value);
    }

    private int _updateTicket;

    public CroppedImage CroppedImage { get; } = new();

    public ImageChooser()
    {
        InitializeComponent();
        ImageFlyout.Opened += ImageFlyout_Opened;
        Loaded += (_, _) => UpdateCroppedImage().Forget();
    }

    private void LoadFiles()
    {
        if (FolderPath.IsNullOrEmpty()) return;
        try
        {
            var files = Directory.GetFiles(FolderPath, "*.png")
                .Select(Path.GetFileName)
                .ToList();
            FileListView.ItemsSource = files;
        }
        catch
        {
            // Ignore folder access errors for now
        }
    }

    private async Task UpdateCroppedImage()
    {
        var ticket = ++_updateTicket;

        // clear first so a previous selection never lingers while loading or when the file is missing
        CroppedImage.ImageSource = null;
        CroppedImage.Rect = null;
        SelectedBorder.Visibility = Visibility.Collapsed;

        if (FileName.IsNullOrEmpty() || FolderPath.IsNullOrEmpty()) return;

        var graphicsService = App.Services!.GetRequiredService<IGraphicsService>();
        var path = Path.IsPathRooted(FileName) ? FileName : Path.Combine(FolderPath, FileName);

        // renamed or deleted image - leave the preview empty
        if (!File.Exists(path)) return;

        var source = await graphicsService.GetImage(path);
        if (ticket != _updateTicket) return;

        if (!ShowGrid)
        {
            if (source.PixelWidth == 0)
            {
                source.ImageOpened += (_, _) => ShowWholeImage().Forget();

                async Task ShowWholeImage()
                {
                    if (ticket != _updateTicket) return;
                    var dims = await GetImageDimensions(path);
                    if (ticket != _updateTicket) return;
                    CroppedImage.ImageSource = source;
                    CroppedImage.Rect = new Rect(0, 0, dims.width, dims.height);
                    UpdateSelectedBorder();
                }
            }

            var dimensions = await GetImageDimensions(path);
            if (ticket != _updateTicket) return;

            CroppedImage.ImageSource = source;
            CroppedImage.Rect = new Rect(0, 0, dimensions.width, dimensions.height);
            UpdateSelectedBorder();
            return;
        }

        var (w, h) = await graphicsService.GetSegmentation(path);
        if (ticket != _updateTicket) return;

        var currentIndex = Index ?? 0;

        if (source.PixelWidth == 0)
        {
            source.ImageOpened += (_, _) => ShowGridCell().Forget();

            async Task ShowGridCell()
            {
                if (ticket != _updateTicket) return;
                var dims = await GetImageDimensions(path);
                if (ticket != _updateTicket) return;

                var cols = (int) (dims.width / w);
                var xPos = (currentIndex % cols) * w;
                var yPos = (currentIndex / cols) * h;
                CroppedImage.Rect = new Rect(xPos, yPos, w, h);
                UpdateSelectedBorder();
            }
        }

        var dimensionsWithGrid = await GetImageDimensions(path);
        if (ticket != _updateTicket) return;

        var columns = (int) (dimensionsWithGrid.width / w);
        var x = (currentIndex % columns) * w;
        var y = (currentIndex / columns) * h;

        CroppedImage.ImageSource = source;
        CroppedImage.Rect = new Rect(x, y, w, h);
        UpdateSelectedBorder();
    }

    private async Task<(double width, double height)> GetImageDimensions(string imagePath)
    {
        if (!File.Exists(imagePath)) return (0, 0);
        var file = await StorageFile.GetFileFromPathAsync(imagePath);
        using var stream = await file.OpenReadAsync();
        var decoder = await BitmapDecoder.CreateAsync(stream);
        return (decoder.PixelWidth, decoder.PixelHeight);
    }

    private void OnTapped(object sender, TappedRoutedEventArgs e)
    {
        FlyoutBase.ShowAttachedFlyout(RootGrid);
    }

    private void ImageFlyout_Opened(object? sender, object e)
    {
        OpenFlyout().Forget();
    }

    private async Task OpenFlyout()
    {
        if (FileListView.ItemsSource == null) LoadFiles();

        // whole image mode: start from the confirmed file so a cancelled pick doesn't linger
        if (!ShowGrid)
        {
            FileListView.SelectedItem = FileName.IsNullOrEmpty() ? null : FileName;
            await LoadPreview(FileListView.SelectedItem as string);
            return;
        }

        // always sync the list to the current file - the control is reused between entities
        FileListView.SelectedItem = null;
        if (!FileName.IsNullOrEmpty()) FileListView.SelectedItem = FileName;

        await LoadFullImage();
        UpdateSelectedBorder();
        ScrollToSelected();
    }

    private async Task LoadFullImage()
    {
        var path = FileName.IsNullOrEmpty()
            ? null
            : Path.IsPathRooted(FileName) ? FileName : Path.Combine(FolderPath, FileName);

        if (path is null || !File.Exists(path))
        {
            FullImage.Source = null;
            SelectedBorder.Visibility = Visibility.Collapsed;
            return;
        }

        var graphicsService = App.Services!.GetRequiredService<IGraphicsService>();
        var bitmapImage = await graphicsService.GetImage(path);

        if (bitmapImage.PixelWidth == 0)
        {
            bitmapImage.ImageOpened += (_, _) =>
            {
                UpdateSelectedBorder();
                ScrollToSelected();
            };
        }

        FullImage.Source = bitmapImage;
    }

    private void FileListView_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // whole image mode only previews - the choice is applied by the confirm button
        if (!ShowGrid)
        {
            _ = LoadPreview(FileListView.SelectedItem as string);
            return;
        }

        if (FileListView.SelectedItem is not string selectedFile) return;

        // a different sheet counts as picked straight away (its first cell, facing down), so a page that saves the pick
        // through the command keeps it even when the chooser closes before a cell is clicked. Opening the chooser
        // re-selects the current sheet, which changes nothing
        var changed = selectedFile != FileName;
        FileName = selectedFile;
        if (changed && OnImageChangedCommand is { } command)
        {
            Index = 0;
            var args = new SpriteSelectedArgs(selectedFile, 0, Direction.Down);
            if (command.CanExecute(args)) command.Execute(args);
        }

        _ = LoadFullImage();
    }

    private void OnConfirmClicked(object sender, RoutedEventArgs e)
    {
        if (FileListView.SelectedItem is string selectedFile) FileName = selectedFile;
        ImageFlyout.Hide();
    }

    private void OnCancelClicked(object sender, RoutedEventArgs e)
    {
        ImageFlyout.Hide();
    }

    // no image at all: the bound file name is emptied, and pages that save the pick through the command get an empty pick
    private void OnClearClicked(object sender, RoutedEventArgs e)
    {
        FileListView.SelectedItem = null;
        FileName = string.Empty;
        Index = 0;

        if (OnImageChangedCommand != null)
        {
            var args = new SpriteSelectedArgs(string.Empty, 0, Direction.Down);
            if (OnImageChangedCommand.CanExecute(args)) OnImageChangedCommand.Execute(args);
        }

        ImageFlyout.Hide();
    }

    private async Task LoadPreview(string? fileName)
    {
        ConfirmButton.IsEnabled = !fileName.IsNullOrEmpty();
        PreviewName.Text = fileName ?? string.Empty;

        if (fileName.IsNullOrEmpty())
        {
            PreviewImage.Source = null;
            return;
        }

        var graphicsService = App.Services!.GetRequiredService<IGraphicsService>();
        var path = Path.IsPathRooted(fileName) ? fileName : Path.Combine(FolderPath, fileName!);
        PreviewImage.Source = await graphicsService.GetImage(path);
    }

    public Visibility PreviewVisibility(bool showGrid) => showGrid ? Visibility.Collapsed : Visibility.Visible;

    private void ScrollToSelected()
    {
        if (CroppedImage.Rect == null) return;
        var y = CroppedImage.Rect.Value.Y;
        ImageScrollViewer.UpdateLayout();
        var offsetY = y - ImageScrollViewer.ViewportHeight / 2 + CroppedImage.Rect.Value.Height / 2;
        ImageScrollViewer.ChangeView(0, offsetY, null);
    }

    private void UpdateSelectedBorder()
    {
        if (FullImage.Source is BitmapImage bitmapImage)
        {
            if (bitmapImage.PixelWidth == 0 || CroppedImage.Rect == null) return;

            var rect = CroppedImage.Rect.Value;

            Canvas.SetLeft(SelectedBorder, rect.X);
            Canvas.SetTop(SelectedBorder, rect.Y);
            SelectedBorder.Width = rect.Width;
            SelectedBorder.Height = rect.Height;
            SelectedBorder.Visibility = Visibility.Visible;

            OverlayCanvas.Width = bitmapImage.PixelWidth;
            OverlayCanvas.Height = bitmapImage.PixelHeight;
            ImageContainer.Width = bitmapImage.PixelWidth;
            ImageContainer.Height = bitmapImage.PixelHeight;
            FullImage.Width = bitmapImage.PixelWidth;
            FullImage.Height = bitmapImage.PixelHeight;
        }
    }

    private void ImageContainer_OnPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        ShowHover(e.GetCurrentPoint(ImageContainer).Position).Forget();
    }

    private async Task ShowHover(Point position)
    {
        if (FileName.IsNullOrEmpty() || FullImage.Source is null) return;
        var graphicsService = App.Services!.GetRequiredService<IGraphicsService>();
        var path = Path.IsPathRooted(FileName) ? FileName : Path.Combine(FolderPath, FileName);
        var (w, h) = await graphicsService.GetSegmentation(path);

        var x = (int) (position.X / w) * w;
        var y = (int) (position.Y / h) * h;

        Canvas.SetLeft(HoverBorder, x);
        Canvas.SetTop(HoverBorder, y);
        HoverBorder.Width = w;
        HoverBorder.Height = h;
        HoverBorder.Visibility = Visibility.Visible;
    }

    private void ImageContainer_OnPointerExited(object sender, PointerRoutedEventArgs e)
    {
        HoverBorder.Visibility = Visibility.Collapsed;
    }

    private void FullImage_OnTapped(object sender, TappedRoutedEventArgs e)
    {
        PickCell(e.GetPosition(ImageContainer)).Forget();
    }

    private async Task PickCell(Point position)
    {
        if (FileName.IsNullOrEmpty() || FullImage.Source is null) return;
        var graphicsService = App.Services!.GetRequiredService<IGraphicsService>();
        var path = Path.IsPathRooted(FileName) ? FileName : Path.Combine(FolderPath, FileName);
        var (w, h) = await graphicsService.GetSegmentation(path);

        var xIndex = (int) (position.X / w);
        var yIndex = (int) (position.Y / h);

        if (FullImage.Source is not BitmapImage bitmapImage) return;
        var columns = (int) (bitmapImage.PixelWidth / w);

        Index = yIndex * columns + xIndex;

        if (OnImageChangedCommand != null)
        {
            var divisions = graphicsService.GetCharacterDivisions(FileName);
            var direction = (Direction) (yIndex % (int) divisions.y);
            var args = new SpriteSelectedArgs(FileName, xIndex, direction);
            if (OnImageChangedCommand.CanExecute(args)) OnImageChangedCommand.Execute(args);
        }

        ImageFlyout.Hide();
    }
}
