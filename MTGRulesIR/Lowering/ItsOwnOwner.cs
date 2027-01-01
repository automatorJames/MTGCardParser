using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "When enchanted creature leaves the battlefield, that creature's controller returns this aura from its owner's graveyard to the
/// battlefield" (Traveling Plague): the graveyard of this card's owner, not of the creature's.
/// </summary>
public static class ItsOwnOwner
{
    public static List<Ability> Restore(List<Ability> abilities) => abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
        node is ObjectFilter { Zone: { Owner: PlayerSelector { Kind: PlayerKind.OwnerOf, Of: Reference { Binding: null, Text: "its" } } owner } zone, With: { } with } filter
            && with.Any(x => x is Related { Relation: Relation.Is, To: Self })
            ? filter with { Zone = zone with { Owner = owner with { Of = new Self() } } } : node)).ToList();
}
