using System.ComponentModel;
using GameLibrary.Models;
using MercuryLibrary.WinUI3Components;

namespace GameMaker.UX.ViewModels.Rows;

/// <summary>
/// One row of a list made from a game collection (a state, an arte, an element ...) that edits the record picked on a
/// page: "this arte removes Poison", "this sword resists Sleep". The row is made once for its record and kept; picking
/// another record only points it there (<see cref="IBindsTo{TTarget}"/>), so a page never rebuilds hundreds of rows
/// when the selection changes. It follows its record's name and icon as they're edited.
/// </summary>
/// <remarks>
/// Not generic on purpose: a DataTemplate's x:DataType can't name a generic type, so templates bind to this class (or
/// one of the row kinds below it) and the generic class under that knows which list of the picked record it edits.
/// </remarks>
public abstract class RecordRow(BaseModel record) : PropertyChangedUpdater
{
    public BaseModel Record => record;

    public string Name => record.Name;

    public GameIcon Icon => record.Icon;

    // RecordRows watches a row's record for as long as the record is in the collection
    internal void Watch() => record.PropertyChanged += OnRecordChanged;

    internal void Unwatch() => record.PropertyChanged -= OnRecordChanged;

    private void OnRecordChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BaseModel.Name)) OnPropertyChanged(nameof(Name));
        else if (e.PropertyName == nameof(BaseModel.Icon)) OnPropertyChanged(nameof(Icon));
    }
}

/// <summary>
/// A row that can be pointed at the record a page has picked (null for none).
/// </summary>
public interface IBindsTo<in TTarget> where TTarget : class
{
    void Bind(TTarget? target);
}
