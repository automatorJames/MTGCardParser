using System.Collections;
using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// A sentence with "or" or "and" that isn't read whole, read once with each of the two things joined: "discard a land card or shrine card" is
/// "discard a land card" and "discard a shrine card", "if a nonland permanent left the battlefield this turn or a spell was warped this turn" is
/// one condition and then the other, "red creatures and white creatures you control gain first strike" one group and the other. Where both
/// readings are complete and differ in one place only, what stands there in each is joined as the sentence joins it: qualifiers, groups,
/// conditions, events, costs or effects. Where they differ in more than that, or in something that can't be joined, the line stays unread.
/// </summary>
public static class Halves
{
    static readonly Regex _joint = new(@",? (?<how>or|and|and/or) (?:(?:when(?:ever)?|if) )?", RegexOptions.IgnoreCase);
    static readonly Regex _negative = new(@"\b(?:no|not|never|neither)\b|n't\b", RegexOptions.IgnoreCase);
    // How many words of each thing are tried, and how many readings of each are compared.
    const int Far = 24;
    const int Kept = 8;
    // "One or more", "less than or equal to", "power and toughness", "you both own and control": one thing said, not two.
    static readonly Regex _oneThing = new(@"(?:\bone or more|\bor (?:less|more|greater|fewer|equal|both|not)\b|\bown and control|\bcontrol and own|\bpower (?:and|or|and/or) (?:base )?toughness|\bpower and/or toughness|\btwo or three|\bone or two|\bfirst or second)", RegexOptions.IgnoreCase);
    // A thing said doesn't end with these: "a human or an | angel".
    static readonly Regex _unended = new(@"(?:^|[\s])(?:an?|the|of|to|from|with|by|in|on|onto|into|target|another|other|each|all|any|that|this|those|its?|your|their|you|is|are|has|have|gets?|gains?|named|or|and|and/or|if|up|than|for|at|be|as|under|non[\w-]*)$", RegexOptions.IgnoreCase);
    // "By vehicles or by creatures with haste", "a land card or a creature card with mana value 3 or less": where the second begins anew, what is said of it isn't said of the first.
    static readonly Regex _begins = new(@"^(?:by|to|from|an?|another|target|each|all)\b", RegexOptions.IgnoreCase);
    static readonly Regex _onlyLast = new(@"^ (?:with|without|that|named|whose|who)\b", RegexOptions.IgnoreCase);
    // What follows both, where the two are things done: "… this turn", not "… that died this turn".
    static readonly Regex _closes = new(@"^(?:$|[.,:;]| (?:until|this turn|if|where|unless|equal|for each|at the|instead|in addition|that way|onto|to your hand|activate)\b)", RegexOptions.IgnoreCase);
    static readonly Regex _listGoesOn = new(@"^(?: (?:or|and/or) |,(?: [^\s,.]+){1,4},? (?:or|and|and/or) |,(?: [^\s,.]+){1,4},)", RegexOptions.IgnoreCase);

    /// <param name="unread">The texts that weren't read: only what is joined there is taken apart.</param>
    /// <param name="read">A line's abilities, if all of it is read.</param>
    public static List<Ability> Read(string text, IReadOnlyCollection<string> unread, string name, Func<string, List<Ability>> read)
    {
        if (string.IsNullOrEmpty(text))
            return null;
        // What stands in parentheses only explains.
        var said = Regex.Replace(text, @" ?\([^()]*\)", "");
        foreach (Match joint in _joint.Matches(said))
        {
            if (said[..joint.Index].Count(x => x == '"') % 2 != 0 || !Within(said, unread, joint.Index)
                || _oneThing.Matches(said).Any(x => x.Index < joint.Index + joint.Length && joint.Index < x.Index + x.Length)
                // The last of three or more ("a swamp, mountain, black permanent, or red permanent") isn't joined with one of them alone.
                || Regex.IsMatch(said[..joint.Index], @",(?: [^\s,.]+){1,4}$") && (joint.Value[0] == ',' || !Regex.IsMatch(said[..joint.Index], @"(?:^|[.] )(?:when|whenever|if|at|as|until|during|{[^,.]+)[^.]*,(?: [^\s,.]+){1,4}$", RegexOptions.IgnoreCase)))
                continue;
            var (before, after) = (said[..joint.Index], said[(joint.Index + joint.Length)..]);
            var how = joint.Groups["how"].Value.ToLowerInvariant() switch { "or" => Connective.Or, "and" => Connective.And, _ => Connective.AndOr };
            var firsts = Ends(after).Where(end => !(_begins.IsMatch(after[..end]) && _onlyLast.IsMatch(after[end..])) && !_unended.IsMatch(after[..end]) && !_listGoesOn.IsMatch(after[end..])).Select(end => (Second: after[..end], Left: after[end..], Read: new Lazy<List<Ability>>(() => read(before + after[end..])))).ToList();
            if (firsts.Where(x => x.Read.Value is not null).Take(Kept).ToList() is not { Count: > 0 } withFirst)
                continue;
            var seconds = Starts(before).Where(start => joint.Value[0] != ',' || _clause.IsMatch(before[..start])).Select(start => (First: before[start..], Start: start, Read: new Lazy<List<Ability>>(() => read(before[..start] + after)))).ToList();
            var withSecond = seconds.Where(x => x.Read.Value is not null).Take(Kept).ToList();
            foreach (var (one, other) in withFirst.SelectMany(x => withSecond.Select(y => (x, y))).Where(x => !Unsaid(x.x.Second, x.y.First, before[..x.y.Start])).OrderBy(x => Unlike(x.y.First, x.x.Second)).ThenBy(x => x.x.Second.Length + x.y.First.Length))
            {
                var clause = before[..other.Start];
                clause = clause[(clause.LastIndexOfAny([',', '.', ':', '—']) + 1)..];
                clause = clause[(Regex.Match(clause, @".*\b(?:if|unless|as long as) ", RegexOptions.IgnoreCase) is { Success: true } asks ? asks.Length : 0)..];
                if (new Joining(how, _negative.IsMatch(clause), other.First, one.Second, one.Left, name).Join(one.Read.Value, other.Read.Value) is { } joined)
                    return joined;
            }
        }
        return null;
    }

    // Where a clause begins.
    static readonly Regex _clause = new(@"(?:^|[.,:—•] |\b(?:then|may|if|when|whenever) )$", RegexOptions.IgnoreCase);
    static readonly Regex _subject = new(@"^(?:(?:that|each|target|an?|any|the|another|enchanted|equipped|this|those|defending)\b(?: \w+)?|\{this\}|you|they|it|he|she|its? \w+|players|your opponents) (?:discards?|sacrifices?|mills?|gains?|loses?|gets?|has|have|is|becomes|plays?|casts?|draws?|can't|may|attacks?|blocks?|dies|enters|puts?|exiles?|copies|reveals?|creates?)\b", RegexOptions.IgnoreCase);

    /// <summary>
    /// Whether the second leaves out who does it, which the first says and what is left of the sentence then doesn't: "whenever an opponent
    /// discards a card or mills one or more cards" isn't "whenever mills one or more cards".
    /// </summary>
    static bool Unsaid(string second, string first, string before) =>
        _subject.IsMatch(first) && !_subject.IsMatch(second) && !Regex.IsMatch(second, @"^(?:an?|the|you|it|they|that|this|\{this\}|another|one|each|any|if|all|two|three|no)\b", RegexOptions.IgnoreCase);

    internal static bool Same(IrNode x, IrNode y) => Joining.Same(x, y);

    /// <summary>How unlike the two are as said: the two things joined mostly have as many words, and begin or end alike.</summary>
    static int Unlike(string first, string second)
    {
        var (one, other) = (first.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries), second.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return 2 * Math.Abs(one.Length - other.Length) - (one[0] == other[0] ? 3 : 0) - (one.Length > 1 && other.Length > 1 && one[^1] == other[^1] ? 1 : 0);
    }

    static bool Within(string said, IReadOnlyCollection<string> unread, int at)
    {
        var found = false;
        foreach (var part in unread)
            if (part is { Length: > 0 } && said.IndexOf(part.Trim(' ', '.'), StringComparison.OrdinalIgnoreCase) is >= 0 and var start)
            {
                found = true;
                if (start <= at && at < start + part.Length)
                    return true;
            }
        return !found;
    }

    /// <summary>Where the second thing said may end: after each of its words, the nearest first, to the end of the sentence.</summary>
    static IEnumerable<int> Ends(string after)
    {
        var words = 0;
        for (var i = 1; i <= after.Length && words < Far; i++)
        {
            if (i < after.Length && after[i] is not (' ' or '.' or ',' or ':'))
                continue;
            words++;
            yield return i;
            if (i == after.Length || after[i] is '.' or ':')
                yield break;
        }
    }

    /// <summary>Where the first thing said may begin: at each word before the joint, the nearest first, within the clause.</summary>
    static IEnumerable<int> Starts(string before)
    {
        var words = 0;
        for (var i = before.Length - 1; i >= 0 && words < Far; i--)
        {
            if (i > 0 && (before[i - 1] != ' ' || before[i] == ' '))
                continue;
            words++;
            yield return i;
            if (i > 1 && before[i - 1] == ' ' && before[i - 2] is '.' or ':' or '—' or ',' or '•')
                yield break;
        }
    }

    /// <summary>Two readings of a sentence put together where they differ.</summary>
    sealed class Joining(Connective how, bool negative, string first, string second, string rest, string name)
    {
        readonly Dictionary<string, string> _names = [];
        // What was joined: where the same two things stand in several places, they are the one joint.
        (IrNode First, IrNode Second, IrNode Joined)? _joined;
        bool _failed;

        bool Or => how != Connective.And;

        public List<Ability> Join(List<Ability> one, List<Ability> other)
        {
            if (one.Count != other.Count || one.Concat(other).Any(Misread))
                return null;
            // "On yourself", "a lander" aren't the card.
            var (ofOne, ofOther) = (one.Sum(Selves), other.Sum(Selves));
            if (ofOne > ofOther && !Told(new Self(), first) || ofOther > ofOne && !Told(new Self(), second))
                return null;
            foreach (var (x, y) in one.Zip(other))
                Match(x, y);
            List<Ability> all = [];
            foreach (var (x, y) in one.Zip(other))
            {
                if (Same(x, y))
                    all.Add(x);
                else if (Node(x, y, false) is Ability ability && !_failed)
                    all.Add(ability);
                else
                    return null;
            }
            return _joined is null ? null : all;
        }

        /// <summary>Signs that a half was read as something else than it says: "choose new targets for target … ability" as choosing the card.</summary>
        static bool Misread(Ability ability) => NodeWalker.Nodes(ability).Any(x => x is ChooseEffect { From: [Self] } or KeywordAction { Objects: Self, Actions: [{ Keyword: "Counter" or "Flip" }] });

        static int Selves(Ability ability) => NodeWalker.Nodes(ability).Count(x => x is Self);

        /// <param name="asked">Whether what is looked at only tells which things are meant, and isn't what something is done to.</param>
        IrNode Node(IrNode x, IrNode y, bool asked)
        {
            if (x is null || y is null)
                return null;
            if (!(_counted && x is CountOf && y is CountOf) && Deeper(x, y, asked || x is Condition or Event or ObjectFilter or Predicate) is { } within)
                return within;
            if (_failed)
                return null;
            if (Here(x, y, asked) is not { } joined)
                return null;
            if (_joined is { } before)
            {
                if (Same(before.First, x) && Same(before.Second, y))
                    return joined;
                _failed = true;
                return null;
            }
            _joined = (x, y, joined);
            return joined;
        }

        /// <summary>The two joined in the parts of them that differ, where those can be.</summary>
        IrNode Deeper(IrNode x, IrNode y, bool asked)
        {
            if (x.GetType() != y.GetType())
                return null;
            var (inCondition, owner) = (_inCondition, _owner);
            _inCondition = x is Condition || _inCondition && x is not ObjectFilter;
            _owner = x as Effect ?? _owner;
            try
            {
                return Parts(x, y, asked);
            }
            finally
            {
                (_inCondition, _owner) = (inCondition, owner);
            }
        }

        // Whether what is looked at is asked about, and the effect it belongs to.
        bool _inCondition;
        Effect _owner;

        IrNode Parts(IrNode x, IrNode y, bool asked)
        {
            var differing = NodeWalker.PropertiesOf(x.GetType()).Where(p => p.CanWrite && p.Name is not ("Binding" or "Antecedent") && !Same(p.GetValue(x), p.GetValue(y))).ToList();
            var saved = _joined;
            Dictionary<System.Reflection.PropertyInfo, object> put = [];
            foreach (var property in differing)
            {
                object joined = (property.GetValue(x), property.GetValue(y)) switch
                {
                    (IrNode a, IrNode b) => Node(a, b, asked),
                    (IEnumerable a and not string, IEnumerable b and not string) when property.PropertyType.IsGenericType => List(a, b, property.PropertyType, asked, x, property.Name),
                    _ => null,
                };
                if (joined is null || !property.PropertyType.IsInstanceOfType(joined))
                {
                    _joined = saved;
                    return null;
                }
                put[property] = joined;
            }
            if (put.Count == 0)
                return null;
            var copy = (IrNode)x.GetType().GetMethod("<Clone>$")!.Invoke(x, null);
            foreach (var (property, value) in put)
                property.SetValue(copy, value);
            return copy;
        }

        object List(IEnumerable a, IEnumerable b, Type type, bool asked, IrNode owner, string property)
        {
            var element = type.GetGenericArguments()[0];
            if (Or && !asked && owner is ChangeText && property == "Words")
                return Listed(element, a.Cast<object>().Concat(b.Cast<object>()));
            if (!typeof(IrNode).IsAssignableFrom(element))
                return null;
            var (one, other) = (a.Cast<IrNode>().ToList(), b.Cast<IrNode>().ToList());
            // "Add {g} or {w}", "one color word with another or one basic land type with another", "play a land or cast a spell": the choices of one effect.
            if (Or && !asked && (owner is AddMana && property == "Options" || owner is MayPlayFrom && property == "Plays"))
                return Listed(element, one.Concat(other));
            if (one.Count != other.Count)
                return null;
            var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(element))!;
            foreach (var (x, y) in one.Zip(other))
            {
                var item = Same(x, y) ? x : Node(x, y, asked);
                if (!element.IsInstanceOfType(item))
                    return null;
                IEnumerable<IrNode> items = !ReferenceEquals(item, x) && item is Sequence { Steps: { } steps } && x is not Sequence && (owner is Sequence || property == "Exceptions") ? steps : !ReferenceEquals(item, x) && item is EitherEvent { Events: { } events } ? events : [item];
                foreach (var each in items)
                    list.Add(each);
            }
            return list;
        }

        static IList Listed(Type element, IEnumerable<object> items)
        {
            var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(element))!;
            foreach (var item in items)
                list.Add(item);
            return list;
        }

        // "Costs {1} less if you control an artifact and {1} less if you control an enchantment": each amount stands with its own condition.
        // So does what "… deals 2 damage to each attacking creature or … deals 2 damage to each blocking creature" says twice.
        readonly bool _repeated = first.Split(' ')[0].Equals(second.Split(' ')[0], StringComparison.OrdinalIgnoreCase) && (Regex.IsMatch(first, @"\b(?:if|as long as|unless)\b", RegexOptions.IgnoreCase) || Regex.IsMatch(first, @"^\S+ (?:creature |artifact |enchantment )?deals ", RegexOptions.IgnoreCase));

        // "… for each red creature and … for each green creature": one that is both counts for both.
        readonly bool _counted = how == Connective.And && first.Contains("for each ", StringComparison.OrdinalIgnoreCase) && second.Contains("for each ", StringComparison.OrdinalIgnoreCase);

        IrNode Here(IrNode x, IrNode y, bool asked) => (x, y) switch
        {
            (not (Effect or Ability), _) when _repeated => null,
            (CountOf a, CountOf b) when _counted => new Arithmetic(a, "Plus", Its(b)),
            // "If you've cast a spell named … and a spell named …": both, where one of a group would do.
            (Selector, Selector) when _inCondition && how == Connective.And => null,
            (ObjectSelector a, ObjectSelector b) => Groups(a, b),
            // "That player or planeswalker": the one that it was.
            (Reference a, Reference b) when Same(a.Binding is null, b.Binding is null) && Told(a, first) && Told(b, second) => a with { Text = $"{a.Text} {(Or ? "or" : "and")} {b.Text}" },
            // Of "exile this or that" one is chosen, which the effect says, not the group.
            (Selector a, Selector b) when Or && !asked && _owner is not (MustBlock or CombatRestriction) && (a is Self || b is Self) => null,
            (Selector a, Selector b) when Told(a, first) && Told(b, second) => new Union([a, Its(b)], how),
            (ObjectFilter a, ObjectFilter b) when Or => Either(a, b),
            // "Is a human or an angel".
            (IsKind { Kinds: [var a], Qualified: null } kind, IsKind { Kinds: [var b], Qualified: null }) when Or => kind with { Kinds = [a, b] },
            // "If this creature didn't attack or come under your control this turn": neither.
            // (Not where each stands with what follows from it: "costs {1} less if you control an artifact and {1} less if you control an enchantment".)
            (Condition a, Condition b) => Or != negative ? new Or([.. a is Or { Conditions: { } either } ? either : [a], Its(b)]) : new And([.. a is And { Conditions: { } both } ? both : [a], Its(b)]),
            (Event a, Event b) when Or && !asked && a is ConditionEvent == b is ConditionEvent => new EitherEvent([.. a is EitherEvent { Events: { } events } ? events : [a], .. Its(b) is EitherEvent { Events: { } more } ? more : [Its(b)]]),
            (PayMana a, PayMana b) when Or => new CostChoice([a, b]),
            (Effect a, Effect b) when Done(a) && Done(b) && _closes.IsMatch(rest) && !Leans(a, b) && (!Or || negative || Chosen(a) && Chosen(b) && a is not Conditional) && SaysWhence(a, b) && !Regrouped(a, b) => Or && !negative && a is not MayPlayFrom
                ? new ChoiceOf([.. a is ChoiceOf { Options: { } options, Chooser: null } ? options : [a], .. Its(b) is ChoiceOf { Options: { } others, Chooser: null } ? others : [Its(b)]])
                : new Sequence(After([.. a is Sequence { Steps: { } steps } ? steps : [a]], [.. b is Sequence { Steps: { } then } ? then : [b]])),
            _ => null,
        };

        /// <summary>One after the other, with what both begin with done once: "look at the top four cards, then put up to two of them back and the rest into your graveyard".</summary>
        List<Effect> After(List<Effect> first, List<Effect> second)
        {
            var shared = first.Zip(second).TakeWhile(x => Same(x.First, x.Second)).Count();
            return [.. first, .. second.Skip(shared == first.Count || shared == second.Count ? 0 : shared).Select(Its)];
        }

        /// <summary>Whether the second speaks of something only the first names: read without it, "it" is something else.</summary>
        bool Leans(Effect a, Effect b) => Regex.IsMatch(second, @"\b(?:it|its|them|their|that|those)\b", RegexOptions.IgnoreCase) && NodeWalker.Nodes(a).Any(x => x is ObjectSelector { Quantifier: not (Quantifier.All or Quantifier.Those or Quantifier.Attached) })
            && !NodeWalker.Nodes(b).OfType<Reference>().Any(x => x.Binding is { } its && _names.ContainsKey(its));

        /// <summary>One player chooses between two effects of their own: where each of several does ("each opponent discards a card or sacrifices a permanent"), the choice isn't yours.</summary>
        static bool Chosen(Effect effect) => NodeWalker.Nodes(effect, x => x is Effect).All(done => NodeWalker.PropertiesOf(done.GetType()).FirstOrDefault(x => x.Name == "Player")?.GetValue(done) is null or PlayerSelector { Kind: PlayerKind.You });

        /// <summary>The same thing done to one group or to another, where the groups can't be put together: the words said are the group's, not what is done.</summary>
        bool Regrouped(Effect a, Effect b) => a.GetType() == b.GetType() && a is not (Sequence or ChoiceOf) && first.Split(' ')[0] != second.Split(' ')[0]
            && NodeWalker.PropertiesOf(a.GetType()).Any(x => x.GetValue(a) is Selector one && x.GetValue(b) is Selector other && one is not Self && other is not Self && !Same(one, other));

        /// <summary>"Play lands or cast spells from your hand": what is said last may be said of both, so it isn't given to one.</summary>
        bool SaysWhence(Effect a, Effect b) => a.GetType() != b.GetType() || !new[] { "from", "until", "this turn", "with" }.Any(x => second.Contains(x, StringComparison.OrdinalIgnoreCase) && !first.Contains(x, StringComparison.OrdinalIgnoreCase));

        /// <summary>An effect that is carried out, not one that says how another is.</summary>
        static bool Done(Effect effect) => effect is not (Replacement or Instead or Conditional or LeadIn or EntersBattlefield or Lasting or LetVariable or Delayed or KeywordAction) || effect is Conditional;

        Selector Groups(ObjectSelector a, ObjectSelector b)
        {
            // "Target attacking or blocking creature", "a villain and/or artifact you control": one group, whichever of the two it is.
            if (Or && a.Quantifier == b.Quantifier && Same(a.Count, b.Count) && a.UpTo == b.UpTo && a.Other == b.Other && a.Filter is not null && b.Filter is not null && Either(a.Filter, b.Filter) is { } either)
                return a with { Filter = either };
            if (!Told(a, first) || !Told(b, second) || Mixed(a.Filter, b.Filter) || Mixed(b.Filter, a.Filter) || Widened(a, b))
                return null;
            // "Put one back and the rest into your graveyard": where the first goes is said with it.
            if (Regex.IsMatch(first, @"\b(?:back|onto|into)\b", RegexOptions.IgnoreCase))
                return null;
            // "X permanents they control and/or cards from their hand" are X in all.
            if (how == Connective.AndOr && (a.Quantifier == Quantifier.Count && a.Count is not Special { Kind: "AnyNumber" } || b.Quantifier == Quantifier.Count && b.Count is not Special { Kind: "AnyNumber" }))
                return null;
            var both = a.Quantifier == Quantifier.Target ? b.Quantifier == Quantifier.Target : b.Quantifier != Quantifier.Target;
            if (Or && !both)
                return null;
            var its = Its(b);
            // One target of either kind goes by one name; two of them by two.
            if (its.Binding is not null)
                its = its with { Binding = Or && a.Quantifier == Quantifier.Target ? a.Binding : a.Binding == its.Binding ? its.Binding + "b" : its.Binding };
            return new Union([a, its], how);
        }

        /// <summary>
        /// Words of the first left standing before the second: "green creatures and white creatures" read as "green white creatures", "a
        /// legendary permanent or an artifact" as "a legendary permanent artifact".
        /// </summary>
        bool Mixed(ObjectFilter these, ObjectFilter those)
        {
            if (these is null || those is null)
                return false;
            var (ours, theirs) = (Said(these), Said(those));
            return Same(these.Kinds, those.Kinds) && ours.Count > 0 && ours.Count < theirs.Count && ours.All(x => theirs.Any(y => Same(x, y)))
                || (these.Kinds ?? []).Any(kind => (those.Qualifiers ?? []).Any(x => !x.Negated && x.Quality == kind.Value)
                    && !(these.Kinds.Concat(those.Kinds ?? []).Any(x => x.Value == "Card") || Regex.IsMatch(second, $@"\b{Regex.Escape(kind.Value)}s?\b", RegexOptions.IgnoreCase)));
        }

        static List<IrNode> Said(ObjectFilter filter) => [.. filter.Qualifiers ?? [], .. filter.With ?? []];

        /// <summary>Whether the first is any at all where the second says whose, where or which: what is said last may be said of both, but where the second begins anew.</summary>
        bool Widened(ObjectSelector a, ObjectSelector b) =>
            !_begins.IsMatch(second) && a.Quantifier is not (Quantifier.Attached or Quantifier.Those) && a.Filter is null or { Controller: null, Zone: null, With: null or { Count: 0 } } && b.Filter is { } filter
            && (filter.Controller is not null || filter.Zone is not null || filter.With?.Count > 0) && a.Quantifier == b.Quantifier && a.Other == b.Other
            && !(a.Filter?.Kinds ?? []).SequenceEqual(filter.Kinds ?? []);

        /// <summary>One filter for what either lets through, where they differ in one word; null where they differ in more.</summary>
        ObjectFilter Either(ObjectFilter a, ObjectFilter b)
        {
            if (!Same(a.Controller, b.Controller) || !Same(a.With, b.With))
                return null;
            if (!Same(a.Zone, b.Zone))
                return Same(a.Kinds, b.Kinds) && Same(a.Qualifiers, b.Qualifiers) && a.Zone is { Zone: { } one } zone && b.Zone is { Zone: { } other } && Same(zone with { Zone = null }, b.Zone with { Zone = null })
                    ? a with { Zone = zone with { Zone = $"{one}/{other}" } } : null;
            if (Same(a.Qualifiers, b.Qualifiers))
                return a.Kinds is [var kind] && b.Kinds is [var another] ? a with { Kinds = [kind, another] } : null;
            if (!Same(a.Kinds, b.Kinds))
                return null;
            var (ours, theirs) = (Only(a.Qualifiers, b.Qualifiers), Only(b.Qualifiers, a.Qualifiers));
            if (ours is not [var mine] || theirs is not [var its])
                return null;
            var shared = (a.Qualifiers ?? []).Where(x => !ReferenceEquals(x, mine)).ToList();
            return a with { Qualifiers = shared.Count == 0 ? null : shared, With = [.. a.With ?? [], new QualifierChoice([mine, its], how)] };
        }

        static List<Qualifier> Only(IReadOnlyList<Qualifier> these, IReadOnlyList<Qualifier> those) => (these ?? []).Where(x => !(those ?? []).Contains(x)).ToList();

        /// <summary>Whether the words can mean this: the card itself only by "this …", "it" or its name ("a land or lander" is no name of Larval Scoutlander).</summary>
        bool Told(Selector selector, string words) => selector switch
        {
            Self => Regex.IsMatch(words, @"\{this\}|~|\bthis\b|^(?:to |of )?(?:it|him|her|them)\b", RegexOptions.IgnoreCase) || name is not null && Regex.Match(words, @"^[\w'-]+") is { Success: true } opens && Regex.IsMatch(name, $@"(?:^|// ){Regex.Escape(opens.Value)}\b", RegexOptions.IgnoreCase),
            Reference { Text: { } text } when text.StartsWith("those ", StringComparison.Ordinal) || text.StartsWith("that ", StringComparison.Ordinal) => words.Contains(text.Split(' ')[^1].TrimEnd('s'), StringComparison.OrdinalIgnoreCase),
            _ => true,
        };

        /// <summary>A part of the second reading with the names the first gives to what both speak of.</summary>
        T Its<T>(T node) where T : IrNode => (T)SelfReferenceRepair.Rewrite(node, x => x switch
        {
            Reference { Binding: { } binding } reference => reference with { Binding = Named(binding) },
            ObjectSelector { Binding: { } binding } selector => selector with { Binding = Named(binding) },
            PlayerSelector { Binding: { } binding } player => player with { Binding = Named(binding) },
            _ => x,
        });

        string Named(string binding) => _names.TryGetValue(binding, out var same) ? same : binding + "b";

        void Match(object x, object y)
        {
            switch (x, y)
            {
                case (IrNode a, IrNode b) when a.GetType() == b.GetType():
                    foreach (var property in NodeWalker.PropertiesOf(a.GetType()))
                        if (property.Name == "Binding" && property.GetValue(a) is string mine && property.GetValue(b) is string its)
                            _names.TryAdd(its, mine);
                        else
                            Match(property.GetValue(a), property.GetValue(b));
                    break;
                case (string, _) or (_, string):
                    break;
                case (IEnumerable a, IEnumerable b):
                    foreach (var (one, other) in a.Cast<object>().Zip(b.Cast<object>()))
                        Match(one, other);
                    break;
            }
        }

        /// <summary>The same but for the names its objects go by.</summary>
        internal static bool Same(object x, object y) => (x, y) switch
        {
            (null, null) => true,
            (null, ICollection { Count: 0 }) or (ICollection { Count: 0 }, null) => true,
            (null, _) or (_, null) => false,
            (string a, string b) => a == b,
            (IrNode a, IrNode b) => ReferenceEquals(a, b) || a.GetType() == b.GetType()
                && NodeWalker.PropertiesOf(a.GetType()).All(p => p.Name is "Binding" or "Antecedent" || Same(p.GetValue(a), p.GetValue(b))),
            (IEnumerable a, IEnumerable b) => a.Cast<object>().ToList() is var one && b.Cast<object>().ToList() is var other && one.Count == other.Count && one.Zip(other).All(z => Same(z.First, z.Second)),
            _ => x.Equals(y),
        };
    }
}
