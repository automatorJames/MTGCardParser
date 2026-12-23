using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Exile that card instead of putting it into your graveyard as it resolves. If you do, return it to your hand at the beginning of the next
/// end step" (Feather, the Redeemed): what follows is done when the spell resolves and is exiled, not as the trigger does.
/// </summary>
public static class AsItResolves
{
    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is Sequence { Steps: [Replacement { Would: ObjectEvent { Events: ["ResolvesIntoGraveyard"] }, Instead: Exile exile } replaced, Conditional { Else: null } after] }
                ? after switch
                {
                    { If: OutcomeCondition { Result: "Did" }, Then: { } then } => replaced with { Instead = new Sequence([exile, .. (then is Sequence { Steps: { } steps } ? steps : [then]).Select(ToIt)]) },
                    // "Then if the exiled card doesn't have suspend, it gains suspend."
                    { If: HasKeywordsCondition asked } => replaced with { Instead = new Sequence([exile, ToIt(after with { If = asked with { Object = new Reference(null, "it") } })]) },
                    _ => node,
                }
                // "Search your library for five cards, exile them in a face-down pile, and shuffle that pile. Then shuffle": what the search does with them.
                : node is Sequence { Steps: [SearchLibrary { Placement: null, Ending: null, Zones: "Library" } search, Exile { Objects: ObjectSelector { Quantifier: Quantifier.Those } found } put, Shuffle ending] }
                    ? search with { Placement = put with { Objects = found with { Filter = (found.Filter ?? new ObjectFilter()) with { Qualifiers = [new Qualifier("Found", Vocabulary: "Provenance")] } } }, Ending = ending }
                : node)).ToList();

    static Effect ToIt(Effect step) => (Effect)SelfReferenceRepair.Rewrite(step, node => node is Self or Reference { Text: "that card" or "it" } ? new Reference(null, "it") : node);
}
