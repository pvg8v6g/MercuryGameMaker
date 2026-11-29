using GameLibrary.Commands;

namespace GameMaker.UX.ViewModels.MediaPlayerPage;

/// <summary>
/// One kind of sound the game plays, as the Media Player lists them: its folder in the game's Audio folder (Key, which
/// picks how it's played), a plain name and a line saying what it's for, and the files in it.
/// </summary>
public sealed class SoundKind(string key, string name, string glyph, string description, string folder)
{
    public string Key => key;

    public string Name => name;

    public string Glyph => glyph;

    public string Description => description;

    public string Folder => folder;

    public IReadOnlyList<string> Files { get; init; } = [];

    public string CountText => Files.Count switch
    {
        0 => "No files yet",
        1 => "1 file",
        _ => $"{Files.Count} files"
    };
}

/// <summary>
/// A sound file in the Media Player's list, with its own play button.
/// </summary>
public sealed class SoundFile(string name, SoundKind kind, Action<SoundFile> play)
{
    public string Name => name;

    public SoundKind Kind => kind;

    public RelayCommand PlayCommand => new(() => play(this));
}
