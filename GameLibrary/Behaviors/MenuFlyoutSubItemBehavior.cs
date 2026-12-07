using System.Collections;
using System.Collections.Specialized;
using System.Windows.Input;
using GameLibrary.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace GameLibrary.Behaviors;

/// <summary>
/// Fills a sub menu from a list, one item per record (shown by its name), each running a view model command with the
/// record: <c>&lt;MenuFlyoutSubItem behaviors:MenuFlyoutSubItemBehavior.ItemsSource="{x:Bind ...}"
/// behaviors:MenuFlyoutSubItemBehavior.Command="{x:Bind ...}" /&gt;</c>. A MenuFlyoutSubItem has no ItemsSource of its own.
/// The menu follows the list when records are added or removed.
/// </summary>
public static class MenuFlyoutSubItemBehavior
{
    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.RegisterAttached(
        "ItemsSource", typeof(IEnumerable), typeof(MenuFlyoutSubItemBehavior), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
        "Command", typeof(ICommand), typeof(MenuFlyoutSubItemBehavior), new PropertyMetadata(null, OnChanged));

    public static IEnumerable? GetItemsSource(DependencyObject obj) => (IEnumerable?) obj.GetValue(ItemsSourceProperty);

    public static void SetItemsSource(DependencyObject obj, IEnumerable? value) => obj.SetValue(ItemsSourceProperty, value);

    public static ICommand? GetCommand(DependencyObject obj) => (ICommand?) obj.GetValue(CommandProperty);

    public static void SetCommand(DependencyObject obj, ICommand? value) => obj.SetValue(CommandProperty, value);

    private static void OnChanged(DependencyObject obj, DependencyPropertyChangedEventArgs e)
    {
        if (obj is not MenuFlyoutSubItem subItem) return;

        if (e.Property == ItemsSourceProperty)
        {
            if (e.OldValue is INotifyCollectionChanged oldList) oldList.CollectionChanged -= Rebuilt(subItem);
            if (e.NewValue is INotifyCollectionChanged newList) newList.CollectionChanged += Rebuilt(subItem);
        }

        Rebuild(subItem);
    }

    // one handler per sub menu, so the one added can be taken off again
    private static readonly Dictionary<MenuFlyoutSubItem, NotifyCollectionChangedEventHandler> Handlers = [];

    private static NotifyCollectionChangedEventHandler Rebuilt(MenuFlyoutSubItem subItem)
    {
        if (!Handlers.TryGetValue(subItem, out var handler))
        {
            handler = (_, _) => Rebuild(subItem);
            Handlers[subItem] = handler;
        }

        return handler;
    }

    private static void Rebuild(MenuFlyoutSubItem subItem)
    {
        subItem.Items.Clear();
        if (GetItemsSource(subItem) is not { } items) return;

        var command = GetCommand(subItem);
        foreach (var item in items)
        {
            subItem.Items.Add(new MenuFlyoutItem
            {
                Text = item is BaseModel model ? model.Name : item?.ToString(),
                Command = command,
                CommandParameter = item
            });
        }

        subItem.IsEnabled = subItem.Items.Count > 0;
    }
}
