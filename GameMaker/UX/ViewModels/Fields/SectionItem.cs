namespace GameMaker.UX.ViewModels.Fields;

/// <summary>
/// A tab of a record editor (an arte's Effects, an enemy's Drops): its name and a Segoe Fluent Icons glyph. What the
/// section template binds to.
/// </summary>
public sealed record SectionItem(string Name, string Glyph);
