using System.Collections;
using System.Collections.Specialized;
using GameLibrary.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace GameMaker.UX.Components.EnginePicker;

/// <summary>
/// Picks one record from a long list (hundreds of animations or artes) by Guid: a box showing the picked record's name
/// that opens a search over a list that only builds the rows on screen. Typing narrows the list by name or Id, Enter
/// takes the highlighted (or first) match. Bound like a ComboBox with SelectedValuePath="Guid": SelectedValue is the
/// record's Guid, null for none.
/// </summary>
public sealed partial class EnginePicker
{
    #region Dependency Properties

    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource), typeof(object), typeof(EnginePicker), new PropertyMetadata(null, OnItemsSourceChanged));

    // the records to pick from, any list of records (an ObservableCollection is followed as it changes)
    public object? ItemsSource
    {
        get => GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    public static readonly DependencyProperty SelectedValueProperty = DependencyProperty.Register(
        nameof(SelectedValue), typeof(object), typeof(EnginePicker), new PropertyMetadata(null, OnShownChanged));

    // the picked record's Guid, null for none
    public object? SelectedValue
    {
        get => GetValue(SelectedValueProperty);
        set => SetValue(SelectedValueProperty, value);
    }

    public static readonly DependencyProperty HeaderProperty = DependencyProperty.Register(
        nameof(Header), typeof(string), typeof(EnginePicker), new PropertyMetadata(null, OnHeaderChanged));

    public string? Header
    {
        get => (string?) GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public static readonly DependencyProperty PlaceholderTextProperty = DependencyProperty.Register(
        nameof(PlaceholderText), typeof(string), typeof(EnginePicker), new PropertyMetadata(null, OnShownChanged));

    public string? PlaceholderText
    {
        get => (string?) GetValue(PlaceholderTextProperty);
        set => SetValue(PlaceholderTextProperty, value);
    }

    public static readonly DependencyProperty IsClearableProperty = DependencyProperty.Register(
        nameof(IsClearable), typeof(bool), typeof(EnginePicker), new PropertyMetadata(false, OnShownChanged));

    public static readonly DependencyProperty ShowIconsProperty = DependencyProperty.Register(
        nameof(ShowIcons), typeof(bool), typeof(EnginePicker), new PropertyMetadata(false, OnShowIconsChanged));

    // each record's icon beside its name, in the list and in the box
    public bool ShowIcons
    {
        get => (bool) GetValue(ShowIconsProperty);
        set => SetValue(ShowIconsProperty, value);
    }

    // an X in place of the caret while something is picked, which picks nothing
    public bool IsClearable
    {
        get => (bool) GetValue(IsClearableProperty);
        set => SetValue(IsClearableProperty, value);
    }

    #endregion

    #region Fields

    // the collection being followed while the picker is on screen
    private INotifyCollectionChanged? _watched;

    #endregion

    #region Constructor

    public EnginePicker()
    {
        InitializeComponent();

        Loaded += (_, _) =>
        {
            Watch(ItemsSource);
            UpdateShown();
        };
        Unloaded += (_, _) => Watch(null);

        PickFlyout.Opening += (_, _) => OnOpening();
        PickFlyout.Opened += (_, _) => SearchBox.Focus(FocusState.Programmatic);
        SearchBox.TextChanged += (_, _) => Filter();
        SearchBox.KeyDown += OnSearchKeyDown;
        ResultsList.ItemClick += (_, e) => Pick(e.ClickedItem as BaseModel);
        ResultsList.KeyDown += OnListKeyDown;
        ClearButton.Click += (_, _) => SelectedValue = null;
    }

    #endregion

    #region Listeners

    private static void OnItemsSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var picker = (EnginePicker) d;
        if (picker.IsLoaded) picker.Watch(e.NewValue);
        picker.UpdateShown();
    }

    private static void OnShownChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((EnginePicker) d).UpdateShown();

    private static void OnShowIconsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var picker = (EnginePicker) d;
        picker.ResultsList.ItemTemplate = (DataTemplate) picker.Resources[picker.ShowIcons ? "IconTemplate" : "NameTemplate"];
        picker.UpdateShown();
    }

    private static void OnHeaderChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var picker = (EnginePicker) d;
        picker.HeaderText.Text = picker.Header ?? string.Empty;
        picker.HeaderText.Visibility = string.IsNullOrEmpty(picker.Header) ? Visibility.Collapsed : Visibility.Visible;
    }

    // a record added or deleted can be the picked one
    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => UpdateShown();

    private void OnSearchKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Enter:
                Pick(ResultsList.SelectedItem as BaseModel ?? ResultsList.Items.FirstOrDefault() as BaseModel);
                e.Handled = true;
                break;
            case VirtualKey.Down when ResultsList.Items.Count > 0:
                if (ResultsList.SelectedIndex < 0) ResultsList.SelectedIndex = 0;
                (ResultsList.ContainerFromIndex(ResultsList.SelectedIndex) as Control)?.Focus(FocusState.Keyboard);
                e.Handled = true;
                break;
        }
    }

    private void OnListKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;

        Pick(ResultsList.SelectedItem as BaseModel);
        e.Handled = true;
    }

    #endregion

    #region Private Methods

    private void Watch(object? source)
    {
        if (_watched is not null) _watched.CollectionChanged -= OnCollectionChanged;
        _watched = source as INotifyCollectionChanged;
        if (_watched is not null) _watched.CollectionChanged += OnCollectionChanged;
    }

    private IEnumerable<BaseModel> Records => (ItemsSource as IEnumerable)?.OfType<BaseModel>() ?? [];

    private BaseModel? Picked => SelectedValue is Guid guid ? Records.FirstOrDefault(x => x.Guid == guid) : null;

    // the box shows the picked record's name (and follows it if it's renamed), or the placeholder
    private void UpdateShown()
    {
        var picked = Picked;
        if (picked is null)
        {
            ShownText.ClearValue(TextBlock.TextProperty);
            ShownText.Text = string.Empty;
            ShownIcon.ClearValue(EngineIcon.EngineIcon.IconProperty);
        }
        else
        {
            ShownText.SetBinding(TextBlock.TextProperty, new Binding { Source = picked, Path = new PropertyPath(nameof(BaseModel.Name)), Mode = BindingMode.OneWay });
            ShownIcon.SetBinding(EngineIcon.EngineIcon.IconProperty, new Binding { Source = picked, Path = new PropertyPath(nameof(BaseModel.Icon)), Mode = BindingMode.OneWay });
        }

        ShownIcon.Visibility = ShowIcons && picked is not null ? Visibility.Visible : Visibility.Collapsed;


        PlaceholderTextBlock.Text = PlaceholderText ?? string.Empty;
        PlaceholderTextBlock.Visibility = picked is null ? Visibility.Visible : Visibility.Collapsed;

        var clears = IsClearable && picked is not null;
        ClearButton.Visibility = clears ? Visibility.Visible : Visibility.Collapsed;
        Caret.Visibility = clears ? Visibility.Collapsed : Visibility.Visible;
    }

    // every opening starts from the whole list, as wide as the box, on the picked record
    private void OnOpening()
    {
        FlyoutRoot.Width = Math.Max(260, PickButton.ActualWidth);
        SearchBox.Text = string.Empty;
        Filter();

        var picked = Picked;
        ResultsList.SelectedItem = picked;
        if (picked is not null) ResultsList.ScrollIntoView(picked, ScrollIntoViewAlignment.Leading);
    }

    private void Filter()
    {
        var text = SearchBox.Text.Trim();
        BaseModel[] matches = text.Length == 0
            ? [.. Records]
            : [.. Records.Where(x => x.Name.Contains(text, StringComparison.OrdinalIgnoreCase) || x.Id.ToString().StartsWith(text, StringComparison.Ordinal))];

        ResultsList.ItemsSource = matches;
        NoResultsText.Visibility = matches.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (text.Length > 0 && matches.Length > 0) ResultsList.SelectedIndex = 0;
    }

    private void Pick(BaseModel? record)
    {
        if (record is null) return;

        SelectedValue = record.Guid;
        PickFlyout.Hide();
    }

    #endregion
}
