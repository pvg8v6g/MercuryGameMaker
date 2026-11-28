using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Runtime.CompilerServices;
using GameLibrary.Models;

namespace GameLibrary.Utilities.Collections;

/// <summary>
/// Finding a record by its Guid without walking the whole collection. Artes point at animations and states, troops at
/// enemies and maps, equipment at artes, all by Guid, and the editor and the battle look those up constantly; with
/// hundreds of artes and animations a walk each time adds up.
/// </summary>
/// <remarks>
/// Each collection gets its own index the first time it's searched. Any change to the collection drops the index and
/// the next search builds it again, so it can't go stale. A record whose Guid is changed while it sits in the
/// collection (rare, a paste sets its Guid before adding it) is still found: a miss falls back to walking the
/// collection, so the answer is always the one FirstOrDefault would give.
/// </remarks>
public static class RecordLookup
{
    #region Fields

    private static readonly ConditionalWeakTable<object, object> Indexes = new();

    #endregion

    #region Functions

    /// <summary>
    /// The record with this Guid, null when there's none (or when <paramref name="id"/> is null or empty).
    /// </summary>
    public static T? ById<T>(this ObservableCollection<T> records, Guid? id) where T : BaseModel
    {
        if (id is not { } guid || guid == Guid.Empty) return null;

        var index = (Index<T>) Indexes.GetValue(records, x => new Index<T>((ObservableCollection<T>) x));
        return index.Find(guid);
    }

    #endregion

    #region Index

    private sealed class Index<T> where T : BaseModel
    {
        private readonly ObservableCollection<T> _records;

        // built when it's next needed; a finished dictionary is only ever read, so a reader on another thread never
        // sees one half made
        private Dictionary<Guid, T>? _byId;

        public Index(ObservableCollection<T> records)
        {
            _records = records;
            ((INotifyCollectionChanged) records).CollectionChanged += (_, _) => _byId = null;
        }

        public T? Find(Guid guid)
        {
            var byId = _byId ?? Build();
            if (byId.TryGetValue(guid, out var record) && record.Guid == guid) return record;

            // not where the index says: a Guid changed in place. Walk once, and rebuild next time if it was there
            var found = _records.FirstOrDefault(x => x.Guid == guid);
            if (found is not null) _byId = null;
            return found;
        }

        private Dictionary<Guid, T> Build()
        {
            var byId = new Dictionary<Guid, T>(_records.Count);

            // the first record with a Guid wins, as with FirstOrDefault
            foreach (var record in _records) byId.TryAdd(record.Guid, record);
            _byId = byId;
            return byId;
        }
    }

    #endregion
}
