using GameLibrary.Commands;
using GameLibrary.Enumerations;
using GameLibrary.Models.GameData;
using GameLibrary.Models.Media;
using GameLibrary.Utilities;
using MercuryLibrary.WinUI3Components;

namespace GameMaker.UX.Models.BattleSettingsPage;

/// <summary>
/// One battle transition's sounds on the Battle page: the sound it starts with and, for one with a second beat (Shatter's
/// break, Slash's split), how long it holds on that beat and the sound it carries on with. The settings get an entry
/// for the transition the first time something is picked, and changes go straight into it.
/// </summary>
public partial class TransitionSoundRow(BattleTransition transition, GameSettings settings, Func<string[]> sfxFiles, Action<AudioFile?> play, Action changed) : PropertyChangedUpdater
{
    #region Constants

    public const string None = "(None)";

    #endregion

    #region Properties

    public BattleTransition Transition => transition;

    public string Name => transition.GetDisplayName();

    public string FirstHeader => BattleTransitionSounds.FirstNameOf(transition);

    public string SecondHeader => BattleTransitionSounds.SecondNameOf(transition);

    // only a transition with a second beat can pause and has a second sound
    public bool HasBeat => BattleTransitionSounds.BeatOf(transition) is not null;

    public string[] SfxFiles => sfxFiles();

    public string? SelectedSound
    {
        get => NameOf(Entry?.Sound);
        set
        {
            // the combo box pushes null while its items are swapped, which would wipe the choice
            if (value is null || value == SelectedSound) return;

            var entry = EnsureEntry();
            entry.Sound = Choose(entry.Sound, value);
            Refresh();
        }
    }

    public bool IsSoundSelected => Entry?.Sound is not null;

    public double SoundVolume
    {
        get => Entry?.Sound?.Volume ?? AudioDefaults.Volume;
        set
        {
            if (Entry?.Sound is not { } sound || double.IsNaN(value)) return;

            sound.Volume = value;
            OnPropertyChanged();
        }
    }

    public double SoundPitch
    {
        get => Entry?.Sound?.Pitch ?? AudioDefaults.Pitch;
        set
        {
            if (Entry?.Sound is not { } sound || double.IsNaN(value)) return;

            sound.Pitch = value;
            OnPropertyChanged();
        }
    }

    public string? SelectedSecondSound
    {
        get => NameOf(Entry?.SecondSound);
        set
        {
            if (value is null || value == SelectedSecondSound) return;

            var entry = EnsureEntry();
            entry.SecondSound = Choose(entry.SecondSound, value);
            Refresh();
        }
    }

    public bool IsSecondSoundSelected => Entry?.SecondSound is not null;

    public double SecondSoundVolume
    {
        get => Entry?.SecondSound?.Volume ?? AudioDefaults.Volume;
        set
        {
            if (Entry?.SecondSound is not { } sound || double.IsNaN(value)) return;

            sound.Volume = value;
            OnPropertyChanged();
        }
    }

    public double SecondSoundPitch
    {
        get => Entry?.SecondSound?.Pitch ?? AudioDefaults.Pitch;
        set
        {
            if (Entry?.SecondSound is not { } sound || double.IsNaN(value)) return;

            sound.Pitch = value;
            OnPropertyChanged();
        }
    }

    // milliseconds the transition holds still on its second beat
    public double Pause
    {
        get => Entry?.Pause ?? 0;
        set
        {
            if (double.IsNaN(value) || (int) Math.Round(value) == (Entry?.Pause ?? 0)) return;

            EnsureEntry().Pause = (int) Math.Round(value);
            OnPropertyChanged();
            changed();
        }
    }

    private BattleTransitionSounds? Entry => settings.SoundsOf(transition);

    #endregion

    #region Commands

    public RelayCommand PlaySoundCommand => field ??= new RelayCommand(() => play(Entry?.Sound), () => IsSoundSelected);

    public RelayCommand PlaySecondSoundCommand => field ??= new RelayCommand(() => play(Entry?.SecondSound), () => IsSecondSoundSelected);

    #endregion

    #region Public Methods

    // the SFX list was read again
    public void RefreshFiles()
    {
        OnPropertyChanged(nameof(SfxFiles));
        OnPropertyChanged(nameof(SelectedSound));
        OnPropertyChanged(nameof(SelectedSecondSound));
    }

    #endregion

    #region Private Methods

    private BattleTransitionSounds EnsureEntry()
    {
        if (Entry is { } entry) return entry;

        entry = new BattleTransitionSounds { Transition = transition };
        settings.TransitionSounds.Add(entry);
        return entry;
    }

    private void Refresh()
    {
        OnPropertyChanged(nameof(SelectedSound));
        OnPropertyChanged(nameof(IsSoundSelected));
        OnPropertyChanged(nameof(SoundVolume));
        OnPropertyChanged(nameof(SoundPitch));
        OnPropertyChanged(nameof(SelectedSecondSound));
        OnPropertyChanged(nameof(IsSecondSoundSelected));
        OnPropertyChanged(nameof(SecondSoundVolume));
        OnPropertyChanged(nameof(SecondSoundPitch));
        PlaySoundCommand.RaiseCanExecuteChanged();
        PlaySecondSoundCommand.RaiseCanExecuteChanged();
        changed();
    }

    private static string NameOf(AudioFile? file) => file?.Name is { Length: > 0 } name ? name : None;

    // none clears the choice, otherwise the file is picked (keeping its volume and pitch)
    private static AudioFile? Choose(AudioFile? current, string value)
    {
        if (value == None) return null;

        current ??= new AudioFile { Path = "SFX" };
        current.Name = value;
        return current;
    }

    #endregion
}
