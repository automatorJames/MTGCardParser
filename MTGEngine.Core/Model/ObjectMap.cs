using System.Collections;

namespace MTGEngine.Core;

/// <summary>
/// The objects of a state by their ids, immutable: a change makes a map that shares all of this one but the sixteen objects around the
/// changed one. Ids are small numbers given out one by one, so looking an object up is two steps into arrays, where a dictionary walks a tree;
/// it is the question the engine asks most. In order of the ids, as an immutable dictionary of them is.
/// </summary>
public sealed class ObjectMap : IReadOnlyCollection<KeyValuePair<ObjectId, GameObject>>
{
    const int Shift = 4, Size = 1 << Shift, Mask = Size - 1;

    // (Cards from outside the game have ids far beyond: GameState.OutsideIds.)
    const int Most = 1 << 14;

    readonly GameObject[][] _parts;
    readonly ImmutableSortedDictionary<int, GameObject> _beyond;
    GameObject[] _values;

    public static readonly ObjectMap Empty = new([], ImmutableSortedDictionary<int, GameObject>.Empty, 0);

    public int Count { get; }

    ObjectMap(GameObject[][] parts, ImmutableSortedDictionary<int, GameObject> beyond, int count) => (_parts, _beyond, Count) = (parts, beyond, count);

    GameObject At(int id) =>
        (uint)id < Most ? (id >> Shift) < _parts.Length && _parts[id >> Shift] is { } part ? part[id & Mask] : null
            : _beyond.GetValueOrDefault(id);

    public bool TryGetValue(ObjectId id, out GameObject found) => (found = At(id.Value)) is not null;

    public bool ContainsKey(ObjectId id) => At(id.Value) is not null;

    public GameObject GetValueOrDefault(ObjectId id) => At(id.Value);

    public GameObject this[ObjectId id] => At(id.Value) ?? throw new KeyNotFoundException($"There is no object {id}.");

    /// <summary>The map with <paramref name="obj"/> under <paramref name="id"/>; this very one when it has its equal there.</summary>
    public ObjectMap SetItem(ObjectId id, GameObject obj)
    {
        ArgumentNullException.ThrowIfNull(obj);
        var known = At(id.Value);
        return ReferenceEquals(known, obj) || known is not null && known.Equals(obj) ? this : With(id.Value, obj, known is null ? 1 : 0);
    }

    public ObjectMap Remove(ObjectId id) => At(id.Value) is null ? this : With(id.Value, null, -1);

    ObjectMap With(int id, GameObject obj, int more)
    {
        if ((uint)id >= Most)
            return new(_parts, obj is null ? _beyond.Remove(id) : _beyond.SetItem(id, obj), Count + more);
        var parts = new GameObject[Math.Max(_parts.Length, (id >> Shift) + 1)][];
        Array.Copy(_parts, parts, _parts.Length);
        var part = new GameObject[Size];
        if (parts[id >> Shift] is { } before)
            Array.Copy(before, part, Size);
        part[id & Mask] = obj;
        parts[id >> Shift] = part;
        return new(parts, _beyond, Count + more);
    }

    /// <summary>The objects, in the order of their ids.</summary>
    public IReadOnlyList<GameObject> Values => All;

    internal GameObject[] All
    {
        get
        {
            if (Volatile.Read(ref _values) is { } known)
                return known;
            var values = new GameObject[Count];
            var n = 0;
            // (Hardly ever is there any beyond, and going through none of them costs as much as through all the others.)
            var beyond = !_beyond.IsEmpty;
            if (beyond)
                foreach (var (_, obj) in _beyond.TakeWhile(x => x.Key < 0))
                    values[n++] = obj;
            foreach (var part in _parts)
                if (part is not null)
                    foreach (var obj in part)
                        if (obj is not null)
                            values[n++] = obj;
            if (beyond)
                foreach (var (_, obj) in _beyond.SkipWhile(x => x.Key < 0))
                    values[n++] = obj;
            Volatile.Write(ref _values, values);
            return values;
        }
    }

    public IEnumerable<ObjectId> Keys => this.Select(x => x.Key);

    public IEnumerator<KeyValuePair<ObjectId, GameObject>> GetEnumerator()
    {
        foreach (var (id, obj) in _beyond.TakeWhile(x => x.Key < 0))
            yield return new(new(id), obj);
        for (var i = 0; i < _parts.Length; i++)
            for (var j = 0; _parts[i] is not null && j < Size; j++)
                if (_parts[i][j] is { } obj)
                    yield return new(new(i << Shift | j), obj);
        foreach (var (id, obj) in _beyond.SkipWhile(x => x.Key < 0))
            yield return new(new(id), obj);
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
