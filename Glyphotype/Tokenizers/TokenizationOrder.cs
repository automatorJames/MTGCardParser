using System.Collections.Concurrent;

namespace Glyphotype.Tokenizers;

/// <summary>The order a grammar's glyphs are tried in: place by place, and within one as their marks say (see <see cref="TokenizationPlace"/>, <see cref="YieldsToAttribute"/>).</summary>
internal sealed class TokenizationOrder
{
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Type, object> _places = new();

    readonly Dictionary<TokenizationPlace, List<Type>> _byPlace;

    /// <summary>The glyphs of its place each glyph yields to by a mark of its own.</summary>
    readonly Dictionary<Type, HashSet<Type>> _yieldsTo = [];
    readonly ConcurrentDictionary<(Type, Type), bool> _settled = new();

    public TokenizationOrder(IEnumerable<Type> types)
    {
        var byPlace = types.GroupBy(PlaceOf).ToDictionary(x => x.Key, x => x.OrderBy(y => y.Name, StringComparer.Ordinal).ToList());
        var placeByName = byPlace.SelectMany(x => x.Value.Select(y => (y.Name, x.Key))).GroupBy(x => x.Name).ToDictionary(x => x.Key, x => x.First().Key);

        foreach (var (place, glyphs) in byPlace)
            ReadMarks(place, glyphs, placeByName);

        _byPlace = byPlace.ToDictionary(x => x.Key, x => Arrange(x.Value));
    }

    /// <summary>The glyphs of <paramref name="place"/>, in the order tried.</summary>
    public IReadOnlyList<Type> Of(TokenizationPlace place) => _byPlace.GetValueOrDefault(place) ?? [];

    public static TokenizationPlace PlaceOf(Type type) =>
        (TokenizationPlace)_places.GetValue(type, x => x.GetCustomAttribute<TokenizationPlaceAttribute>(inherit: false)?.Place
            ?? (x.IsDefined(typeof(DependentAttribute)) ? TokenizationPlace.Dependent : TokenizationPlace.Ordinary));

    /// <summary>What's wrong with the place <paramref name="type"/> is given, or null.</summary>
    public static string GetPlaceError(Type type) =>
        type.IsDefined(typeof(DependentAttribute)) && type.GetCustomAttribute<TokenizationPlaceAttribute>(inherit: false) is { } own
            ? $"{type.Name} is both [Dependent] and [{own.Place}] - a dependent glyph is tried with the dependent ones" : null;

    /// <summary>Whether a mark, or several one after the other, say which of the two reads a text both fit - or their places do.</summary>
    public bool Settles(Type first, Type second) =>
        PlaceOf(first) != PlaceOf(second) || _settled.GetOrAdd((first, second), x => Reaches(x.Item1, x.Item2) || Reaches(x.Item2, x.Item1));

    bool Reaches(Type from, Type to)
    {
        var seen = new HashSet<Type>();
        var pending = new Stack<Type>([from]);

        while (pending.TryPop(out var type))
            foreach (var next in _yieldsTo.GetValueOrDefault(type) ?? [])
            {
                if (next == to)
                    return true;

                if (seen.Add(next))
                    pending.Push(next);
            }

        return false;
    }

    void ReadMarks(TokenizationPlace place, List<Type> glyphs, Dictionary<string, TokenizationPlace> placeByName)
    {
        var marks = glyphs.Select(x => (Type: x, Names: (x.GetCustomAttribute<YieldsToAttribute>(inherit: false)?.Names ?? []).ToHashSet())).Where(x => x.Names.Count > 0).ToList();

        if (marks.Count == 0)
            return;

        var byName = glyphs.ToLookup(x => x.Name);
        var namesOf = marks.ToDictionary(x => x.Type, x => x.Names);
        var markersOf = glyphs.ToDictionary(x => x, x => x.GetInterfaces().Select(y => y.Name).ToHashSet());

        foreach (var (type, names) in marks)
        {
            var yieldsTo = _yieldsTo[type] = [];

            foreach (var name in names)
            {
                if (name == type.Name)
                    throw new InvalidOperationException($"{type.Name} yields to itself");

                if (byName.Contains(name))
                    yieldsTo.UnionWith(byName[name]);
                else if (placeByName.TryGetValue(name, out var other))
                    throw new InvalidOperationException($"{type.Name} yields to {name}, but {name}'s place is {other} and its own {place}, so which goes first is settled already - remove the mark, or change a place");
                else
                    yieldsTo.UnionWith(glyphs.Where(x => x != type && (name == nameof(Glyph) || markersOf[x].Contains(name))
                        && !(namesOf.TryGetValue(x, out var its) && (its.Contains(name) || its.Contains(type.Name)))));
            }
        }
    }

    /// <summary><paramref name="glyphs"/>, which are in order of name, each moved after the last of those it yields to.</summary>
    List<Type> Arrange(List<Type> glyphs)
    {
        var position = glyphs.Select((type, index) => (type, index)).ToDictionary(x => x.type, x => x.index);
        var waitingFor = glyphs.ToDictionary(x => x, x => _yieldsTo.GetValueOrDefault(x)?.Count ?? 0);
        var awaited = _yieldsTo.Where(x => position.ContainsKey(x.Key)).SelectMany(x => x.Value.Select(y => (First: y, Then: x.Key))).ToLookup(x => x.First, x => x.Then);
        var ready = new PriorityQueue<Type, int>(glyphs.Where(x => waitingFor[x] == 0).Select(x => (x, position[x])));
        var arranged = new List<Type>();

        while (ready.TryDequeue(out var next, out _))
        {
            arranged.Add(next);

            foreach (var then in awaited[next])
                if (--waitingFor[then] == 0)
                    ready.Enqueue(then, position[then]);
        }

        if (arranged.Count == glyphs.Count)
            return arranged;

        // What is left waits for something that is left as well: following it from any of them comes back around.
        var left = glyphs.Except(arranged).ToHashSet();
        var path = new List<Type> { left.First() };

        while (true)
        {
            var next = _yieldsTo[path[^1]].First(left.Contains);

            if (path.IndexOf(next) is >= 0 and var start)
                throw new InvalidOperationException($"Glyphs yield to each other in a circle: {string.Join(" -> ", path.Skip(start).Append(next).Select(x => x.Name))}");

            path.Add(next);
        }
    }
}
