using GameLibrary.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Markup;

namespace GameMaker.UX.Components.Fields;

/// <summary>
/// The card at the top of a record editor: the record's icon and name, whatever else the page puts under the name
/// (<see cref="Details"/>, an arte's description), a line saying what the record does, the problems that would stop it
/// working, who uses it, and a Start From a Template button when the page has templates.
/// </summary>
[ContentProperty(Name = nameof(Details))]
public sealed partial class RecordCard
{
    public static readonly DependencyProperty RecordProperty = DependencyProperty.Register(
        nameof(Record), typeof(BaseModel), typeof(RecordCard), new PropertyMetadata(null));

    public BaseModel? Record
    {
        get => (BaseModel?) GetValue(RecordProperty);
        set => SetValue(RecordProperty, value);
    }

    public static readonly DependencyProperty DetailsProperty = DependencyProperty.Register(
        nameof(Details), typeof(object), typeof(RecordCard), new PropertyMetadata(null));

    public object? Details
    {
        get => GetValue(DetailsProperty);
        set => SetValue(DetailsProperty, value);
    }

    public static readonly DependencyProperty NamePlaceholderProperty = DependencyProperty.Register(
        nameof(NamePlaceholder), typeof(string), typeof(RecordCard), new PropertyMetadata("Name"));

    public string NamePlaceholder
    {
        get => (string) GetValue(NamePlaceholderProperty);
        set => SetValue(NamePlaceholderProperty, value);
    }

    public static readonly DependencyProperty SummaryProperty = DependencyProperty.Register(
        nameof(Summary), typeof(string), typeof(RecordCard), new PropertyMetadata(string.Empty));

    public string Summary
    {
        get => (string) GetValue(SummaryProperty);
        set => SetValue(SummaryProperty, value);
    }

    public static readonly DependencyProperty ProblemsProperty = DependencyProperty.Register(
        nameof(Problems), typeof(object), typeof(RecordCard), new PropertyMetadata(null));

    public object? Problems
    {
        get => GetValue(ProblemsProperty);
        set => SetValue(ProblemsProperty, value);
    }

    public static readonly DependencyProperty HasProblemsProperty = DependencyProperty.Register(
        nameof(HasProblems), typeof(bool), typeof(RecordCard), new PropertyMetadata(false));

    public bool HasProblems
    {
        get => (bool) GetValue(HasProblemsProperty);
        set => SetValue(HasProblemsProperty, value);
    }

    public static readonly DependencyProperty UsedByProperty = DependencyProperty.Register(
        nameof(UsedBy), typeof(string), typeof(RecordCard), new PropertyMetadata(string.Empty));

    public string UsedBy
    {
        get => (string) GetValue(UsedByProperty);
        set => SetValue(UsedByProperty, value);
    }

    // the templates (TemplateItem) for the Start From a Template button, none for no button
    public static readonly DependencyProperty TemplatesProperty = DependencyProperty.Register(
        nameof(Templates), typeof(object), typeof(RecordCard), new PropertyMetadata(null));

    public object? Templates
    {
        get => GetValue(TemplatesProperty);
        set => SetValue(TemplatesProperty, value);
    }

    // what a template keeps, under the flyout's title ("The name, icon and description stay as they are.")
    public static readonly DependencyProperty TemplatesNoteProperty = DependencyProperty.Register(
        nameof(TemplatesNote), typeof(string), typeof(RecordCard), new PropertyMetadata(string.Empty));

    public string TemplatesNote
    {
        get => (string) GetValue(TemplatesNoteProperty);
        set => SetValue(TemplatesNoteProperty, value);
    }

    // the record's icon (from the icon sheets) beside its name; off for records whose picture is something else, like a
    // balloon's row or a prop's image, which the page puts in Details instead
    public static readonly DependencyProperty ShowsIconProperty = DependencyProperty.Register(
        nameof(ShowsIcon), typeof(bool), typeof(RecordCard), new PropertyMetadata(true));

    public bool ShowsIcon
    {
        get => (bool) GetValue(ShowsIconProperty);
        set => SetValue(ShowsIconProperty, value);
    }

    public RecordCard()
    {
        InitializeComponent();
    }
}
