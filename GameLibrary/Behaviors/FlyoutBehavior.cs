using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace GameLibrary.Behaviors;

/// <summary>
/// Closes a flyout when a button inside it is clicked, for a flyout of choices (Add Effect, Start From a Template) whose
/// buttons are made from a list and run a view model command: <c>&lt;Flyout behaviors:FlyoutBehavior.HidesOnButtonTap="True"&gt;</c>.
/// Taps anywhere else in the flyout (scrolling it) leave it open.
/// </summary>
public static class FlyoutBehavior
{
    public static readonly DependencyProperty HidesOnButtonTapProperty = DependencyProperty.RegisterAttached(
        "HidesOnButtonTap", typeof(bool), typeof(FlyoutBehavior), new PropertyMetadata(false, OnHidesOnButtonTapChanged));

    // the content already listened to, so opening the flyout again doesn't add a second handler
    private static readonly DependencyProperty HookedProperty = DependencyProperty.RegisterAttached(
        "Hooked", typeof(bool), typeof(FlyoutBehavior), new PropertyMetadata(false));

    public static bool GetHidesOnButtonTap(DependencyObject obj) => (bool) obj.GetValue(HidesOnButtonTapProperty);

    public static void SetHidesOnButtonTap(DependencyObject obj, bool value) => obj.SetValue(HidesOnButtonTapProperty, value);

    private static void OnHidesOnButtonTapChanged(DependencyObject obj, DependencyPropertyChangedEventArgs e)
    {
        if (obj is not Flyout flyout || e.NewValue is not true) return;

        flyout.Opened += (_, _) =>
        {
            if (flyout.Content is not UIElement content || (bool) content.GetValue(HookedProperty)) return;

            content.SetValue(HookedProperty, true);
            content.AddHandler(UIElement.TappedEvent, new TappedEventHandler((_, args) =>
            {
                if (IsInButton(args.OriginalSource as DependencyObject)) flyout.Hide();
            }), true);
        };
    }

    private static bool IsInButton(DependencyObject? element)
    {
        for (var at = element; at is not null; at = VisualTreeHelper.GetParent(at))
        {
            if (at is ButtonBase) return true;
        }

        return false;
    }
}
