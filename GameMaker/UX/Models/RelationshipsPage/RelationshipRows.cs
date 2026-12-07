using System.Collections.ObjectModel;
using GameLibrary.Commands;
using GameLibrary.Models.Relationships;
using MercuryLibrary.WinUI3Components;

namespace GameMaker.UX.Models.RelationshipsPage;

/// <summary>
/// One actor's card on the Relationships page: the range and start, the tiers, the burned bridge and any other tier
/// names. Works straight on the RelationshipEntry; the number boxes work in doubles, so the whole numbers are wrapped.
/// </summary>
public class RelationshipEntryRow : PropertyChangedUpdater
{
    #region Fields

    private readonly RelationshipEntry _entry;

    #endregion

    #region Constructors

    public RelationshipEntryRow(RelationshipEntry entry, string actorName, Action<RelationshipEntryRow> remove)
    {
        _entry = entry;
        ActorName = actorName;
        RemoveCommand = new RelayCommand(() => remove(this));
        Tiers = new ObservableCollection<RelationshipTierRow>(entry.Tiers.Select(x => new RelationshipTierRow(x, RemoveTier, Refresh)));
        TierSets = new ObservableCollection<RelationshipTierSetRow>(entry.TierSets.Select(x => new RelationshipTierSetRow(x, RemoveTierSet)));
    }

    #endregion

    #region Properties

    public RelationshipEntry Entry => _entry;

    public string ActorName { get; }

    public double Min
    {
        get => _entry.Min;
        set => SetNumber(value, x => _entry.Min = x, _entry.Min);
    }

    public double Max
    {
        get => _entry.Max;
        set => SetNumber(value, x => _entry.Max = x, _entry.Max);
    }

    public double Start
    {
        get => _entry.Start;
        set => SetNumber(value, x => _entry.Start = x, _entry.Start);
    }

    public bool Burns
    {
        get => _entry.Burns;
        set
        {
            if (_entry.Burns == value) return;
            _entry.Burns = value;
            OnPropertyChanged();
            Refresh();
        }
    }

    public double BurnAt
    {
        get => _entry.BurnAt;
        set => SetNumber(value, x => _entry.BurnAt = x, _entry.BurnAt);
    }

    public string BurnSwitch
    {
        get => _entry.BurnSwitch;
        set
        {
            if (_entry.BurnSwitch == value) return;
            _entry.BurnSwitch = value;
            OnPropertyChanged();
            Refresh();
        }
    }

    public ObservableCollection<RelationshipTierRow> Tiers { get; }

    public ObservableCollection<RelationshipTierSetRow> TierSets { get; }

    // the card in plain words: where it starts and what that tier is called
    public string Summary
    {
        get
        {
            var start = _entry.Clamp(_entry.Start);
            var tier = RelationshipEntry.TierName(_entry.Tiers, start);
            var text = $"Ranges from {_entry.Min} to {_entry.Max} and starts at {start}" + (tier.Length > 0 ? $", which is {tier}." : ".");
            if (_entry is { Burns: true, BurnSwitch.Length: > 0 }) text += $" Reaching {_entry.BurnAt} turns on {_entry.BurnSwitch} for good.";
            return text;
        }
    }

    #endregion

    #region Commands

    public RelayCommand RemoveCommand { get; }

    public RelayCommand AddTierCommand => field ??= new RelayCommand(() =>
    {
        RelationshipTier tier = new() { Name = "New tier", From = _entry.Tiers.Count == 0 ? _entry.Min : _entry.Tiers.Max(x => x.From) + 1 };
        _entry.Tiers.Add(tier);
        Tiers.Add(new RelationshipTierRow(tier, RemoveTier, Refresh));
        Refresh();
    });

    public RelayCommand AddTierSetCommand => field ??= new RelayCommand(() =>
    {
        RelationshipTierSet set = new();
        _entry.TierSets.Add(set);
        TierSets.Add(new RelationshipTierSetRow(set, RemoveTierSet));
    });

    #endregion

    #region Private Methods

    private void SetNumber(double value, Action<int> set, int current, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (double.IsNaN(value) || (int) Math.Round(value) == current) return;
        set((int) Math.Round(value));
        OnPropertyChanged(name);
        Refresh();
    }

    private void RemoveTier(RelationshipTierRow row)
    {
        _entry.Tiers.Remove(row.Tier);
        Tiers.Remove(row);
        Refresh();
    }

    private void RemoveTierSet(RelationshipTierSetRow row)
    {
        _entry.TierSets.Remove(row.Set);
        TierSets.Remove(row);
    }

    private void Refresh() => OnPropertyChanged(nameof(Summary));

    #endregion
}

/// <summary>A tier: its name and the value it starts at.</summary>
public class RelationshipTierRow(RelationshipTier tier, Action<RelationshipTierRow> remove, Action changed) : PropertyChangedUpdater
{
    public RelationshipTier Tier => tier;

    public string Name
    {
        get => tier.Name;
        set
        {
            if (tier.Name == value) return;
            tier.Name = value;
            OnPropertyChanged();
            changed();
        }
    }

    public double From
    {
        get => tier.From;
        set
        {
            if (double.IsNaN(value) || (int) Math.Round(value) == tier.From) return;
            tier.From = (int) Math.Round(value);
            OnPropertyChanged();
            changed();
        }
    }

    public RelayCommand RemoveCommand => field ??= new RelayCommand(() => remove(this));
}

/// <summary>Other tier names, used while a switch is on.</summary>
public class RelationshipTierSetRow : PropertyChangedUpdater
{
    #region Constructors

    public RelationshipTierSetRow(RelationshipTierSet set, Action<RelationshipTierSetRow> remove)
    {
        Set = set;
        RemoveCommand = new RelayCommand(() => remove(this));
        Tiers = new ObservableCollection<RelationshipTierRow>(set.Tiers.Select(x => new RelationshipTierRow(x, RemoveTier, () => { })));
    }

    #endregion

    #region Properties

    public RelationshipTierSet Set { get; }

    public string Switch
    {
        get => Set.Switch;
        set
        {
            if (Set.Switch == value) return;
            Set.Switch = value;
            OnPropertyChanged();
        }
    }

    public ObservableCollection<RelationshipTierRow> Tiers { get; }

    #endregion

    #region Commands

    public RelayCommand RemoveCommand { get; }

    public RelayCommand AddTierCommand => field ??= new RelayCommand(() =>
    {
        RelationshipTier tier = new() { Name = "New tier", From = Set.Tiers.Count == 0 ? 0 : Set.Tiers.Max(x => x.From) + 1 };
        Set.Tiers.Add(tier);
        Tiers.Add(new RelationshipTierRow(tier, RemoveTier, () => { }));
    });

    #endregion

    #region Private Methods

    private void RemoveTier(RelationshipTierRow row)
    {
        Set.Tiers.Remove(row.Tier);
        Tiers.Remove(row);
    }

    #endregion
}
