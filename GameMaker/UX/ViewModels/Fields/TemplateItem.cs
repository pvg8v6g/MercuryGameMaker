using GameLibrary.Commands;

namespace GameMaker.UX.ViewModels.Fields;

/// <summary>
/// A starting point for a record (a Strike arte, a Poison state): its name, a line saying what it makes, an icon, and
/// the command that sets the picked record up as one. What the template button template binds to.
/// </summary>
public sealed class TemplateItem(string name, string description, string glyph, Func<Task> apply)
{
    public string Name => name;

    public string Description => description;

    // a Segoe Fluent Icons glyph
    public string Glyph => glyph;

    public AsyncRelayCommand ApplyCommand => new(apply);
}
