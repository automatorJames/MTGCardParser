using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Create a 1/1 cleric creature token. It has "…, sacrifice this token: return a card named Deathpact Angel from your graveyard to
/// the battlefield."" (also Rekindling Phoenix, Sound the Call): a card's own name in an ability it gives a token is that card's
/// name. Kept as "the name of what has this ability" it would be the token's.
/// </summary>
public static class NamedInTokens
{
    public static List<Ability> Restore(List<Ability> abilities, string cardName)
    {
        if (string.IsNullOrEmpty(cardName))
            return abilities;
        var name = cardName.Split(" // ")[0];
        IrNode ByName(IrNode node)
        {
            if (node is not ObjectFilter { Qualifiers: { } qualifiers } filter || !qualifiers.Any(IsThis))
                return node;
            var rest = qualifiers.Where(x => !IsThis(x)).ToList();
            return filter with { Qualifiers = rest.Count == 0 ? null : rest, With = [.. filter.With ?? [], new Named(name)] };
        }
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is TokenSpec { Abilities: { Count: > 0 } given } token && given.Select(x => (Ability)SelfReferenceRepair.Rewrite(x, ByName)).ToList() is var named && !named.SequenceEqual(given, ReferenceEqualityComparer.Instance)
                ? token with { Abilities = named } : node)).ToList();
    }

    static bool IsThis(Qualifier qualifier) => qualifier is { Quality: nameof(Distinction.NamedThis), Negated: false };
}

/// <summary>
/// "A creature or basic land card" (The Huntsman's Redemption), "a planeswalker or basic Plains card" (Worzel, the Protector), "a
/// land or legendary Turtle card" (Definitely Not a Turtle): any creature card, or a land card that is basic. The "or" had been
/// read as between "creature" and "basic", both of a land, so that no creature could be taken.
/// </summary>
public static class KindOrNarrowerKind
{
    public static List<Ability> Restore(List<Ability> abilities, string text) =>
        string.IsNullOrEmpty(text) || !text.Contains(" or ", StringComparison.OrdinalIgnoreCase) ? abilities
            : abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is ObjectFilter filter ? Apart(filter, text) : node)).ToList();

    static ObjectFilter Apart(ObjectFilter filter, string text)
    {
        if (filter is not { Kinds: null or { Count: 0 } or [{ Value: nameof(ObjectKind.Card) }], Qualifiers: [{ Negated: false, Vocabulary: "CardType" or "CreatureType" or "LandType" or "Subtype" } last], With: { } with }
            || with.OfType<QualifierChoice>().ToList() is not [{ Conjunction: Connective.Or, Options: [{ Negated: false, Vocabulary: "CardType" } wide, { Vocabulary: "Supertype" } narrow] } choice]
            || !Regex.IsMatch(text, $@"\b{Regex.Escape(wide.Quality)} or {Regex.Escape(narrow.Quality)} {Regex.Escape(last.Quality)}\b", RegexOptions.IgnoreCase))
            return filter;
        return filter with
        {
            Kinds = [new Term(wide.Quality, wide.Vocabulary)],
            Qualifiers = null,
            With = [new QualifiedKind(new Term(last.Quality, last.Vocabulary), [narrow]), .. with.Where(x => !ReferenceEquals(x, choice))],
        };
    }
}
