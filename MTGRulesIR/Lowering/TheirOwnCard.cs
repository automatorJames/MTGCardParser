using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "The exiled card's owner may cast that card without paying its mana cost" (Spell Queller): "that card" is the card whose owner it is, which
/// nothing the ability did before has named.
/// </summary>
public static class TheirOwnCard
{
    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is PlayCard { Player: PlayerSelector { Kind: PlayerKind.OwnerOf, Of: ObjectSelector { Filter.With: [Related { Relation: Relation.ExiledWith }] } owned }, Card: ObjectSelector { Quantifier: Quantifier.Those } said } play && Bare(said.Filter)
                ? play with { Card = owned } : node)).ToList();

    static bool Bare(ObjectFilter filter) =>
        filter is null or { Kinds: null or { Count: 0 }, Qualifiers: null or { Count: 0 }, With: null or { Count: 0 }, Zone: null, Controller: null };
}
