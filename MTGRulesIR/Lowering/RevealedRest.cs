using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Reveal cards from the top of your library until you reveal a creature card. Put that card onto the battlefield and all other cards
/// revealed this way into your graveyard" (Oath of Druids): what the reveal turned up besides the card is "the rest" that every other
/// wording of it names.
/// </summary>
public static class RevealedRest
{
    public static List<Ability> Restore(List<Ability> abilities)
    {
        if (!abilities.SelectMany(NodeWalker.Nodes).Any(x => x is RevealUntil))
            return abilities;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is ObjectSelector { Quantifier: Quantifier.All, Binding: null, Filter: { Kinds: [{ Value: nameof(ObjectKind.Card) }] kinds, With: null, Zone: null, Controller: null, Qualifiers: [var first, var second] } } others
                && (first.Quality, second.Quality) is ("RevealedThisWay", "Other") or ("Other", "RevealedThisWay") && !first.Negated && !second.Negated
                ? new ObjectSelector(Quantifier.Rest, new ObjectFilter(Kinds: kinds)) : node)).ToList();
    }
}
