using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Sacrifice another creature or an artifact" (Mold Folk, Skullport Merchant): one permanent of either kind. "Destroy all lands or
/// all creatures" (Catastrophe): one group or the other, chosen as it's done. A list joined with "or" had been read as if it said
/// "and": both were sacrificed, and everything was destroyed.
/// </summary>
public static class EitherOne
{
    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            Sacrifice { Objects: Union { Conjunction: Connective.Or } either } sacrifice when OfEitherKind(either) is { } one => sacrifice with { Objects = one },
            Destroy { Objects: Union { Conjunction: Connective.Or } groups } destroy when groups.Members.All(x => x is ObjectSelector { Quantifier: Quantifier.All }) =>
                new ChoiceOf(groups.Members.Select(x => (Effect)(destroy with { Objects = x })).ToList()),
            _ => node,
        })).ToList();

    /// <summary>The parts as one selector, where they differ only in kind; null where one says more ("a plains or a white permanent").</summary>
    static ObjectSelector OfEitherKind(Union either)
    {
        List<Term> kinds = [];
        foreach (var member in either.Members)
            if (member is ObjectSelector { Quantifier: Quantifier.Any, Count: null, Filter: { Controller: null, With: null or { Count: 0 }, Zone: null, Kinds: [var kind] } filter })
                switch (filter.Qualifiers)
                {
                    case null or { Count: 0 }:
                        kinds.Add(kind);
                        break;
                    // "A blood token": there are no others.
                    case [{ Negated: false, Vocabulary: "CreatureType" } made] when kind.Value == "Token":
                        kinds.Add(new Term(made.Quality, made.Vocabulary));
                        break;
                    default:
                        return null;
                }
            else
                return null;
        return new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: kinds), Other: either.Members.Any(x => x is ObjectSelector { Other: true }), Binding: ((ObjectSelector)either.Members[0]).Binding);
    }
}
