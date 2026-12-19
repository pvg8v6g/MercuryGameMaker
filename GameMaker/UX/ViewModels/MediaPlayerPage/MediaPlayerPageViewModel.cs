using GameLibrary.Utilities;
using GameLibrary.Commands;
using GameLibrary.Models.Media;
using GameLibrary.Services.Media;
using GameMaker.UX.Resources;

namespace GameMaker.UX.ViewModels.MediaPlayerPage;

/// <summary>
/// The Media Player: the kinds of sound the game plays (music, ambience, jingles, sound effects, footsteps) with what
/// each is for, the files of the picked kind to search and play, and a player card with the volume and pitch to hear
/// them at, the way a page command would play them.
/// </summary>
public class MediaPlayerPageViewModel(IMediaService mediaService, IAudioService audioService) : BaseViewModel
{
    #region Properties

    public IReadOnlyList<SoundKind> Kinds
    {
        get;
        private set => SetField(ref field, value);
    } = [];

    public int KindIndex
    {
        get;
        set
        {
            if (field == value) return;
            SetField(ref field, value);
            OnPropertyChanged(nameof(Kind));
            RefreshFiles();
        }
    } = -1;

    public SoundKind? Kind => KindIndex >= 0 && KindIndex < Kinds.Count ? Kinds[KindIndex] : null;

    // narrows the file list to names containing it
    public string Filter
    {
        get;
        set
        {
            SetField(ref field, value);
            RefreshFiles();
        }
    } = string.Empty;

    public IReadOnlyList<SoundFile> Files
    {
        get;
        private set => SetField(ref field, value);
    } = [];

    public string FilesNote
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    public SoundFile? SelectedFile
    {
        get;
        set
        {
            SetField(ref field, value);
            ControlsEnabled = value is not null;
            OnPropertyChanged(nameof(SelectedName));
            OnPropertyChanged(nameof(SelectedNote));
        }
    }

    public string SelectedName => SelectedFile?.Name ?? "Nothing picked";

    public string SelectedNote => SelectedFile is { } file
        ? $"{file.Kind.Name}. {file.Kind.Description}"
        : "Pick a sound below and press its play button, or pick it and press Play here.";

    public double Volume
    {
        get;
        set
        {
            SetField(ref field, value);
            OnPropertyChanged(nameof(VolumeText));
        }
    } = AudioDefaults.Volume;

    public string VolumeText => $"{Volume * 100:0}%";

    public double Pitch
    {
        get;
        set
        {
            SetField(ref field, value);
            OnPropertyChanged(nameof(PitchText));
        }
    } = AudioDefaults.Pitch;

    public string PitchText => Math.Abs(Pitch - 1) < 0.001 ? "100% (as recorded)" : $"{Pitch * 100:0}%";

    public bool ControlsEnabled
    {
        get;
        private set => SetField(ref field, value);
    }

    #endregion

    #region Commands

    public RelayCommand PlayCommand => new(PlaySound);

    public RelayCommand StopCommand => new(StopSound);

    public RelayCommand ResetCommand => new(() =>
    {
        Volume = AudioDefaults.Volume;
        Pitch = AudioDefaults.Pitch;
    });

    #endregion

    #region Actions

    // the folders are read again each visit, so files dropped in meanwhile show
    protected override Task LoadedAction()
    {
        var picked = Kind?.Key;
        Kinds =
        [
            Load("BGM", "Music", "", "Plays on a loop behind a map or a battle until something else plays.", mediaService.GetBgmPath()),
            Load("BGS", "Ambience", EngineIcons.Ambience, "Loops under the music: rain, wind, a crackling fire, a crowd.", mediaService.GetBgsPath()),
            Load("ME", "Jingles", EngineIcons.Jingles, "A short tune that plays once, like a victory fanfare or an item found.", mediaService.GetMePath()),
            Load("SFX", "Sound Effects", "", "A one-off sound: a sword hit, a door, a menu click.", mediaService.GetSfxPath()),
            Load("Footsteps", "Footsteps", EngineIcons.Footsteps, "Played as characters walk, picked by what they're walking on.", mediaService.GetFootstepsPath())
        ];

        var index = Kinds.ToList().FindIndex(x => x.Key == picked);
        if (index < 0) index = 0;
        if (index == KindIndex) RefreshFiles();
        else KindIndex = index;
        OnPropertyChanged(nameof(Kind));
        return Task.CompletedTask;
    }

    private static SoundKind Load(string key, string name, string glyph, string description, string folder) =>
        new(key, name, glyph, description, folder)
        {
            Files = Directory.Exists(folder) ? Directory.GetFiles(folder).Select(Path.GetFileName).OfType<string>().Order(StringComparer.OrdinalIgnoreCase).ToArray() : []
        };

    private void RefreshFiles()
    {
        if (Kind is not { } kind)
        {
            Files = [];
            FilesNote = string.Empty;
            return;
        }

        Files = kind.Files.Where(x => string.IsNullOrEmpty(Filter) || x.Contains(Filter, StringComparison.OrdinalIgnoreCase)).Select(x => new SoundFile(x, kind, PlayFile)).ToArray();
        FilesNote = kind.Files.Count == 0
            ? $"There are no files here yet. Put them in {kind.Folder}."
            : Files.Count == 0
                ? $"No file name has \"{Filter}\" in it."
                : $"From {kind.Folder}.";
    }

    private void PlayFile(SoundFile file)
    {
        SelectedFile = file;
        PlaySound();
    }

    private void PlaySound()
    {
        if (SelectedFile is not { } file) return;

        switch (file.Kind.Key)
        {
            case "BGM":
                audioService.PlayBgm(file.Name, Volume, Pitch).Forget();
                break;
            case "BGS":
                audioService.PlayBgs(file.Name, Volume, Pitch).Forget();
                break;
            case "ME":
                audioService.PlayMe(file.Name, Volume, Pitch).Forget();
                break;
            case "SFX":
                audioService.PlaySfx(file.Name, Volume, Pitch);
                break;
            case "Footsteps":
                audioService.PlayFootstep(file.Name, Volume, Pitch);
                break;
        }
    }

    private void StopSound()
    {
        audioService.StopBgm();
        audioService.StopBgs();
        audioService.StopMe();
        audioService.StopSfx();
    }

    #endregion
}
