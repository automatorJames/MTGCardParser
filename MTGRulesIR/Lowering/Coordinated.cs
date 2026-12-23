using System.Collections;
using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// A sentence said of several things at once, read once for each of them where it isn't read as one: "skeletons you control and other zombies
/// you control get +1/+1" is "skeletons you control get +1/+1" and "other zombies you control get +1/+1", and "counter target activated ability,
/// triggered ability, or noncreature spell" is three sentences that counter one target. All of them must be read completely and be the same
/// but for the thing they are said of, which is then all of them together (<see cref="Union"/>), any condition being all or either of them.
/// </summary>
public static class Coordinated
{
    // What joins the last two, with the comma of a list of three or more.
    static readonly Regex _join = new(@"(,)? (and/or|and|or) ", RegexOptions.IgnoreCase);

    // A phrase that may belong to the last of them only, or to all: "artifacts and creatures with flying" is left alone.
    static readonly Regex _whose = new(@"^(?:with|without|that|that's|that're|named|attached|other than|of|if|as long as|unless|and|or|except|where|who|whose|which)\b", RegexOptions.IgnoreCase);

    // What may stand before the first of them and be said of all. A describing word there may be the first one's only: "white creatures and
    // blue creatures" aren't "white blue creatures".
    static readonly Regex _shared = new(@"(?:^|[.,:•—] ?|\b(?:target|targets|each|all|other|another|any|a|an|the|of|to|from|into|onto|in|on|by|for|if|when|whenever|while|as long as|unless|until|than|among|is|are|was|be|become|becomes|has|have|gain|gains|had|cast|casts|control|controls|counter|destroy|exile|tap|untap|return|sacrifice|choose|discard|put|reveal|copy|cost|get|gets|can|can't|must|and|or|that's|your) )$", RegexOptions.IgnoreCase);

    // No thing of its own: "a legendary permanent or an | artifact", "one, two, or three target creatures".
    static readonly Regex _nothing = new(@"^(?:(?:a|an|the|each|all|every|other|another|any|target|one|two|three|x|up|to|own|control|\{this\} deals .*|this \w+ deals .*)(?: |$))+$|^(?:\{this\}|this \w+) deals ", RegexOptions.IgnoreCase);

    static readonly Regex _article = new(@"^(?:(?:a|an|the|each|all|other|another|any|target|this|that) )+", RegexOptions.IgnoreCase);

    const int Longest = 12;

    /// <summary><paramref name="text"/>'s abilities, put together from its readings with each of the things joined in it; null when it joins none, or they aren't read. <paramref name="unread"/> is what of it isn't read as it stands, and <paramref name="read"/> gives a line's abilities if all of it is read.</summary>
    public static List<Ability> Read(string text, IReadOnlyList<string> unread, Func<string, List<Ability>> read)
    {
        if (string.IsNullOrEmpty(text) || text.Length > 600)
            return null;
        // What stands in parentheses only explains.
        var said = Regex.Replace(text, @" ?\([^()]*\)", "");
        // One sentence is what keeps the line from being read, or joining the things in it won't have it read.
        if (Sentences(said).Where(x => unread.Any(y => y is null || said[x.From..x.To].Contains(y.Trim('(', ' ', '.', '"'), StringComparison.OrdinalIgnoreCase))).ToList() is not [var sentence])
            return null;
        Dictionary<string, List<Ability>> before = [];
        List<Ability> Once(string part) => before.TryGetValue(part, out var known) ? known : before[part] = read(part);
        foreach (Match join in _join.Matches(said))
            if (join.Index >= sentence.From && join.Index + join.Length <= sentence.To && !Otherwise(said[sentence.From..join.Index], said[(join.Index + join.Length)..sentence.To]) && !Within(said, join.Index) && Read(said, join, Once) is { } whole)
                return whole;
        return null;
    }

    /// <summary>
    /// What isn't joined as things are. "Other than that creature or this equipment" (Saw) is neither, not other than one of the two; in "a spell
    /// named peer through depths and a spell named reach through mists" (Sift Through Sands) the first name ends where the "and" is; and "+1/+1 for
    /// each creature you control and +1/+1 for each aura you control" (Eidolon of Countless Battles) counts what is both twice. Halves reads them.
    /// </summary>
    static bool Otherwise(string before, string after) =>
        Regex.IsMatch(before, @"\bother than [^,]*$", RegexOptions.IgnoreCase)
        || Regex.IsMatch(before, @"\bnamed [^,]*$", RegexOptions.IgnoreCase) && Regex.IsMatch(after, @"^an? \w+ named\b", RegexOptions.IgnoreCase)
        || Regex.IsMatch(before, @"\bfor each\b", RegexOptions.IgnoreCase) && Regex.IsMatch(after, @"^[+\-−]\d+/[+\-−]\d+ for each\b", RegexOptions.IgnoreCase);

    static IEnumerable<(int From, int To)> Sentences(string said)
    {
        var from = 0;
        foreach (Match stop in Regex.Matches(said, @"[.]""? (?=[^ ])"))
        {
            yield return (from, stop.Index + 1);
            from = stop.Index + stop.Length;
        }
        yield return (from, said.Length);
    }

    static List<Ability> Read(string said, Match join, Func<string, List<Ability>> read)
    {
        var from = said.LastIndexOfAny(['.', '"', ':', '—', '•'], join.Index) + 1;
        while (from < join.Index && said[from] == ' ')
            from++;
        var end = said.IndexOfAny(['.', '"', ',', ':'], join.Index + join.Length);
        if (end < 0)
            end = said.Length;
        var connective = join.Groups[2].Value.ToLowerInvariant() switch { "and" => Connective.And, "or" => Connective.Or, _ => Connective.AndOr };
        // The items before the last: one, or the commas' in a list, the longest list first.
        var before = said[from..join.Index];
        var commas = join.Groups[1].Success ? Regex.Matches(before, ", ").Select(x => x.Index).ToList() : [];
        // The last item's end, the nearest first: what follows is said of all.
        var ends = Regex.Matches(said[(join.Index + join.Length)..end], @"(?<=[^ ])(?= |$)").Select(x => join.Index + join.Length + x.Index).Take(Longest).ToList();
        for (var items = 0; items <= commas.Count; items++)
        {
            if (join.Groups[1].Success && items == commas.Count)
                break;
            var opens = join.Groups[1].Success ? commas[items] : before.Length;
            var middle = join.Groups[1].Success ? before[opens..].Split(", ", StringSplitOptions.RemoveEmptyEntries).ToList() : [];
            // The first item's start, the nearest first: what stands before it is said of all.
            var starts = Regex.Matches(before[..opens], @"(?<=^| )(?=[^ ])").Select(x => x.Index).Reverse().Take(Longest).ToList();
            foreach (var till in ends)
            {
                var after = said[till..];
                if (_whose.IsMatch(after.TrimStart()))
                    continue;
                var last = said[(join.Index + join.Length)..till];
                foreach (var start in starts)
                {
                    List<string> things = [before[start..opens], .. middle, last];
                    var ahead = said[..(from + start)];
                    if (!_shared.IsMatch(ahead))
                        continue;
                    if (things.Any(x => _nothing.IsMatch(x)) || !Alike(things, after, connective))
                        continue;
                    List<List<Ability>> readings = [];
                    foreach (var thing in Enumerable.Reverse(things))
                    {
                        if (read(ahead + thing + after) is not { } one)
                            break;
                        readings.Add(one);
                    }
                    if (readings.Count == things.Count && Together(Enumerable.Reverse(readings).ToList(), connective) is { } whole)
                        return whole;
                }
            }
        }
        return null;
    }

    /// <summary>Whether what follows can be said of each of the things as it is of the last.</summary>
    static bool Alike(List<string> things, string after, Connective connective)
    {
        var bare = things.Select(x => _article.Replace(x, "")).ToList();
        var next = Regex.Match(after, @"^ (\w+)").Groups[1].Value;
        // "Creatures attacking your opponents and/or planeswalkers they control": those are attacked too.
        if (Regex.IsMatch(things[0], @"\battacking (?:you|your|a|the|that)\b", RegexOptions.IgnoreCase))
            return false;
        if (next.Length > 0)
        {
            // "Attacking creature and blocking | creature": the noun is each one's own.
            if (bare.Any(x => x.Split(' ')[^1].TrimEnd('s').Equals(next.TrimEnd('s'), StringComparison.OrdinalIgnoreCase)))
                return false;
            // "Red instant or sorcery | spell": the first word may be said of both.
            if (!_article.IsMatch(things[^1]) && !bare[^1].Contains(' ') && bare[..^1].Any(x => x.Contains(' ')))
                return false;
            // "This spell and four cards from your graveyard": only the cards are there.
            if (Regex.IsMatch(after, "^ (?:from|in|on) ") && things.Any(x => Regex.IsMatch(x, @"^(?:this \w+|\{this\}|it|you)$", RegexOptions.IgnoreCase)))
                return false;
        }
        // "To each attacking creature or … to each blocking creature": one or the other is chosen, not both.
        return connective != Connective.Or || !things.Any(x => Regex.IsMatch(x, "^(?:each|all) ", RegexOptions.IgnoreCase));
    }

    static bool Within(string said, int at) => said[..at].Count(x => x == '"') % 2 == 1;

    static List<Ability> Together(List<List<Ability>> readings, Connective connective)
    {
        if (readings.Any(x => x.Count != readings[0].Count))
            return null;
        List<IReadOnlyList<IrNode>> joined = [];
        List<Ability> whole = [];
        for (var i = 0; i < readings[0].Count; i++)
        {
            if (Joined(readings.Select(x => (IrNode)x[i]).ToList(), connective, joined) is not Ability one)
                return null;
            whole.Add(one);
        }
        return joined.Count > 0 && joined.Skip(1).All(x => Same(joined[0], x)) ? Named(whole) : null;
    }

    /// <summary>
    /// What the sentences call by one name ("… and it can't be blocked"): a target of either kind keeps the name, all of a group are said once more in
    /// its place, and things chosen one by one have no name together (null then).
    /// </summary>
    static List<Ability> Named(List<Ability> abilities)
    {
        var used = abilities.SelectMany(NodeWalker.Nodes).OfType<Reference>().Where(x => x.Binding is not null).Select(x => x.Binding).ToHashSet();
        // "Target enchanted creature or enchantment creature gets +1/+1 and gains trample": one target of both effects.
        used.UnionWith(abilities.SelectMany(NodeWalker.Nodes).OfType<Union>().SelectMany(x => x.Members.OfType<ObjectSelector>().Where(y => y.Quantifier == Quantifier.Target && y.Binding is not null).Select(y => y.Binding).Distinct())
            .GroupBy(x => x).Where(x => x.Count() > 1).Select(x => x.Key));
        Dictionary<string, Union> groups = [];
        var lost = false;
        IrNode Members(IrNode node)
        {
            if (node is not Union { Members: var members } union || !members.Any(x => x is ObjectSelector))
                return node;
            var named = members.OfType<ObjectSelector>().Select(x => x.Binding).FirstOrDefault(x => x is not null && used.Contains(x));
            if (members.All(x => x is ObjectSelector { Quantifier: Quantifier.Target }))
                return union with { Members = members.Cast<ObjectSelector>().Select(x => (Selector)(x with { Binding = named })).ToList() };
            var bare = union with { Members = members.Select(x => x is ObjectSelector thing ? thing with { Binding = null } : x).ToList() };
            if (named is null)
                return bare;
            if (members.All(x => x is Self or PlayerSelector or ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each }))
                groups[named] = bare;
            else
                lost = true;
            return bare;
        }
        abilities = abilities.Select(x => (Ability)SelfReferenceRepair.Rewrite(x, Members)).ToList();
        if (lost)
            return null;
        abilities = abilities.Select(x => (Ability)SelfReferenceRepair.Rewrite(x, Apart)).ToList();
        return groups.Count == 0 ? abilities : abilities.Select(x => (Ability)SelfReferenceRepair.Rewrite(x, node => node is Reference { Binding: { } name } && groups.TryGetValue(name, out var group) ? group : node)).ToList();
    }

    /// <summary>
    /// "Artifact cards and red creature cards in your hand have warp", "instant, sorcery, and planeswalker spells that player casts cost {2}
    /// less": what is given to cards and spells is given to each kind of them on its own.
    /// </summary>
    static IrNode Apart(IrNode node)
    {
        static bool Elsewhere(Selector group) => group is Union { Conjunction: not Connective.Or, Members: var members } && members.All(x => x is ObjectSelector or Self or PlayerSelector)
            && members.OfType<ObjectSelector>().Any(x => x.Filter is { } filter && (filter.Zone is not null || filter.Kinds?.Any(k => k.Value == "Spell") == true));
        return node switch
        {
            Pump { Objects: Union given } pump when Elsewhere(given) => new Sequence(given.Members.Select(x => (Effect)(pump with { Objects = x })).ToList()),
            CostModification { Spells: Union cast } cost when Elsewhere(cast) => new Sequence(cast.Members.Select(x => (Effect)(cost with { Spells = x })).ToList()),
            Lasting { Effect: Sequence { Steps: var steps } } lasting when steps.Count > 1 && steps.All(x => x is CostModification) => new Sequence(steps.Select(x => (Effect)(lasting with { Effect = x })).ToList()),
            _ => node,
        };
    }

    static bool Same(object a, object b) => (a, b) switch
    {
        (null, null) => true,
        (IrNode x, IrNode y) => x.GetType() == y.GetType() && NodeWalker.PropertiesOf(x.GetType()).All(p => Same(p.GetValue(x), p.GetValue(y))),
        (string x, string y) => x == y,
        (IEnumerable x, IEnumerable y) => x.Cast<object>().ToList() is var l && y.Cast<object>().ToList() is var m && l.Count == m.Count && l.Zip(m).All(z => Same(z.First, z.Second)),
        _ => Equals(a, b),
    };

    /// <summary>The nodes as one, where all they differ in is a thing they are said of; null when they differ otherwise. <paramref name="joined"/> gets what was put together at each place.</summary>
    static IrNode Joined(IReadOnlyList<IrNode> nodes, Connective connective, List<IReadOnlyList<IrNode>> joined)
    {
        if (nodes.Skip(1).All(x => Same(nodes[0], x)))
            return nodes[0];
        if (nodes.All(x => x is Selector))
        {
            var members = nodes.Cast<Selector>().ToList();
            if (!members.All(x => Listable(x, connective)) || members.OfType<ObjectSelector>().Select(x => x.Quantifier == Quantifier.Target).Distinct().Count() > 1)
                return null;
            // Things of either of two kinds are the things of both kinds.
            if (connective == Connective.Or && members.All(x => x is ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each }))
                connective = Connective.And;
            joined.Add(nodes);
            return new Union(members.SelectMany(x => x is Union { Members: var more } inner && inner.Conjunction == connective ? more : [x]).ToList(), connective);
        }
        // "If you control a forest and a plains": each is asked for itself, but in a number of them they count together.
        if (nodes.All(x => x is Condition) && connective != Connective.AndOr
            && !nodes.All(x => x is CompareCount or CountCondition || NodeWalker.Nodes(x).Any(y => y is ObjectSelector { Quantifier: Quantifier.Count, Count: not Fixed { Value: 1 } })))
        {
            joined.Add(nodes);
            return connective == Connective.And ? new And(nodes.Cast<Condition>().ToList()) : new Or(nodes.Cast<Condition>().ToList());
        }
        if (nodes.Any(x => x is null || x.GetType() != nodes[0].GetType()))
            return null;
        IrNode copy = null;
        foreach (var property in NodeWalker.PropertiesOf(nodes[0].GetType()))
        {
            var values = nodes.Select(x => property.GetValue(x)).ToList();
            if (values.Skip(1).All(x => Same(values[0], x)))
                continue;
            object value = null;
            if (values.All(x => x is IrNode))
            {
                value = Joined(values.Cast<IrNode>().ToList(), connective, joined);
                // "Exile a permanent you control or a card from your hand": one of them, which the engine asks for as one of a number.
                if (value is Union { Conjunction: Connective.Or } either && nodes[0] is Exile or ChangeZone or Sacrifice or Reveal && either.Members.All(x => x is ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count }))
                    value = either with { Members = either.Members.Cast<ObjectSelector>().Select(x => (Selector)(x.Quantifier == Quantifier.Any ? x with { Quantifier = Quantifier.Count, Count = new Fixed(1) } : x)).ToList() };
            }
            else if (values.All(x => x is IReadOnlyList<KeywordInstance>) && connective == Connective.And)
            {
                // "Protection from instants and from sorceries": both of them.
                var lists = values.Cast<IReadOnlyList<KeywordInstance>>().ToList();
                if (lists.Any(x => x.Count != 1) || lists.Any(x => x[0].Keyword != "Protection"))
                    return null;
                joined.Add(lists.Select(x => (IrNode)x[0]).ToList());
                value = lists.Select(x => x[0]).ToList();
            }
            else if (values.All(x => x is IEnumerable and not string) && property.PropertyType.IsGenericType && typeof(IrNode).IsAssignableFrom(property.PropertyType.GetGenericArguments()[0]))
            {
                var lists = values.Select(x => ((IEnumerable)x).Cast<IrNode>().ToList()).ToList();
                if (lists.Any(x => x.Count != lists[0].Count))
                    return null;
                var typed = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(property.PropertyType.GetGenericArguments()[0]))!;
                for (var i = 0; i < lists[0].Count; i++)
                {
                    if (Joined(lists.Select(x => x[i]).ToList(), connective, joined) is not { } one)
                        return null;
                    typed.Add(one);
                }
                if (!property.PropertyType.IsAssignableFrom(typed.GetType()))
                    return null;
                value = typed;
            }
            if (value is null || !property.CanWrite)
                return null;
            copy ??= (IrNode)nodes[0].GetType().GetMethod("<Clone>$")!.Invoke(nodes[0], null);
            property.SetValue(copy, value);
        }
        return copy;
    }

    /// <summary>Whether several such things are all of them (with "and") or one of them (with "or").</summary>
    static bool Listable(Selector thing, Connective connective) => thing switch
    {
        Self => connective == Connective.And,
        PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent } => connective == Connective.Or,
        PlayerSelector { Of: null } => true,
        ObjectSelector { Quantifier: Quantifier.Target } => connective == Connective.Or,
        ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each } => true,
        ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count } => true,
        Union { Members: var members } union => union.Conjunction == connective && members.All(x => Listable(x, connective)),
        _ => false,
    };
}
