using System.Text.RegularExpressions;
using MTGGlyphs.GlyphDefinitions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Cleric, rogue, warrior, and wizard spells you cast cost {1} less" (The Destined Warrior), "each beast, camel, horse, elephant, and
/// wolf creature you control" (Jandor): something of any one of the types. The words had been read as asking for all of them at once.
/// And "an enchantment creature or legendary creature" (Regent's Authority), where the noun is said twice: a creature that is either.
/// "A Saga or enchantment creature" (Satsuki, the Living Lore) is a Saga, creature or not, or an enchantment creature.
/// </summary>
public static class TypeLists
{
    static readonly Regex _aside = new(@"\([^()]*\)");
    static readonly Regex _list = new(@"\b(?<item>[a-z]+)(?:, (?<item>[a-z]+))+,? (?:and/or|and|or) (?<item>[a-z]+) (?:creature|artifact|permanent|spell|card)s?\b", RegexOptions.IgnoreCase);
    static readonly Regex _oneOf = new(@"\bthat's (?<item>[a-z]+)(?:, (?<item>[a-z]+))+,? or (?<item>[a-z]+)\b", RegexOptions.IgnoreCase);
    static readonly Regex _twice = new(@"\b(?<first>[a-z]+) (?<noun>creature|artifact|enchantment|land|permanent) or (?<second>[a-z]+) \k<noun>\b", RegexOptions.IgnoreCase);

    static readonly Regex _subtypeFirst = new(@"\b(?<subtype>saga|aura|vehicle|equipment) or (?<type>enchantment|artifact) creature\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text))
            return abilities;
        var said = _aside.Replace(text, "");
        var lists = _list.Matches(said).Select(x => x.Groups["item"].Captures.Select(c => c.Value).ToList()).ToList();
        var twice = _twice.Matches(said).ToList();
        // "A spell that's white, blue, black, or red" (Quirion Dryad): one of the colors will do.
        var oneOf = _oneOf.Matches(said).Select(x => x.Groups["item"].Captures.Select(c => c.Value).ToList()).ToList();
        var subtypes = _subtypeFirst.Matches(said).ToList();
        if (lists.Count == 0 && twice.Count == 0 && oneOf.Count == 0 && subtypes.Count == 0)
            return abilities;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
        {
            if (node is QualifierChoice { Conjunction: Connective.And } all && oneOf.Any(list => list.Count == all.Options.Count && all.Options.All(x => list.Any(word => Is(x, word)))))
                return all with { Conjunction = Connective.Or };
            if (node is not ObjectFilter filter || filter.Qualifiers is not { Count: > 0 } && filter.With?.Any(x => x is QualifierChoice) != true)
                return node;
            foreach (var list in lists)
                filter = AnyOf(filter, list);
            foreach (var match in twice)
                filter = Either(filter, match.Groups["first"].Value, match.Groups["second"].Value, match.Groups["noun"].Value);
            foreach (var match in subtypes)
                filter = SubtypeOr(filter, match.Groups["subtype"].Value, match.Groups["type"].Value);
            return filter;
        })).ToList();
    }

    static ObjectFilter AnyOf(ObjectFilter filter, List<string> list)
    {
        bool Listed(Qualifier x) => !x.Negated && list.Any(word => Is(x, word));
        var asked = (filter.Qualifiers ?? []).Where(Listed).ToList();
        var choice = (filter.With ?? []).OfType<QualifierChoice>().FirstOrDefault(x => x.Options.All(Listed));
        // (Only the last word may be left of the list: "cleric, rogue, warrior, wizard, and/or ally cards", Tazri, Beacon of Unity.)
        if (choice is null ? asked.Count < 2 : asked.Count == 0 && choice.Options.Count >= list.Count)
            return filter;
        var known = asked.Concat(choice?.Options ?? []).ToList();
        // A word the reading dropped ("vampire, cleric, and/or demon spells", Master of Dark Rites) is a card type or a creature type, or the list isn't understood.
        var options = list.Select(word => known.FirstOrDefault(x => Is(x, word))
            ?? (Enum.TryParse<CardType>(word, true, out var card) ? new Qualifier(card.ToString(), Vocabulary: nameof(CardType)) : Enum.TryParse<CreatureType>(word, true, out var type) ? new Qualifier(type.ToString(), Vocabulary: nameof(CreatureType)) : null)).ToList();
        if (options.Contains(null))
            return filter;
        var rest = (filter.Qualifiers ?? []).Except(asked).ToList();
        return filter with { Qualifiers = rest.Count == 0 ? null : rest, With = [.. (filter.With ?? []).Where(x => !ReferenceEquals(x, choice)), new QualifierChoice(options)] };
    }

    /// <summary>"Saga or enchantment creature": a card of either kind, and in both cases of the type (a Saga is an enchantment).</summary>
    static ObjectFilter SubtypeOr(ObjectFilter filter, string subtype, string type)
    {
        if (filter.Kinds is not [{ Value: "Creature" } creature]
            || filter.With?.OfType<QualifierChoice>().FirstOrDefault(x => x is { Conjunction: Connective.Or, Options: [var one, var other] } && Is(one, subtype) && Is(other, type)) is not { } choice)
            return filter;
        var with = filter.With.Where(x => !ReferenceEquals(x, choice)).ToList();
        return filter with
        {
            Kinds = [new Term(choice.Options[0].Quality, choice.Options[0].Vocabulary), creature],
            Qualifiers = [.. filter.Qualifiers ?? [], choice.Options[1]],
            With = with.Count == 0 ? null : with,
        };
    }

    static ObjectFilter Either(ObjectFilter filter, string first, string second, string noun)
    {
        var choice = (filter.With ?? []).OfType<QualifierChoice>().FirstOrDefault(x => x is { Conjunction: Connective.Or, Options: [var one, var other] } && Is(one, noun) && Is(other, second));
        if (choice is null || filter.Qualifiers?.FirstOrDefault(x => Is(x, first)) is not { } lead)
            return filter;
        var rest = filter.Qualifiers.Where(x => !ReferenceEquals(x, lead) && !Is(x, noun)).ToList();
        if (filter.Kinds?.Any(x => x.Value.Equals(noun, StringComparison.OrdinalIgnoreCase)) != true)
            rest.Add(choice.Options[0]);
        return filter with { Qualifiers = rest.Count == 0 ? null : rest, With = filter.With.Select(x => ReferenceEquals(x, choice) ? new QualifierChoice([lead, choice.Options[1]]) : x).ToList() };
    }

    static bool Is(Qualifier x, string word) => !x.Negated && x.Quality.Equals(word, StringComparison.OrdinalIgnoreCase);
}
