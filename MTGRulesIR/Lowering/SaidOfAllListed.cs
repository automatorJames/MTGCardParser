using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Target tapped merfolk or kithkin creature" (Wellgabber Apothecary): either is a creature and either is tapped, where the word had gone to
/// the first of the two alone. "Ally creatures you control get +x/+x …, where x is the number of colors among those creatures" (General
/// Tazri): among those that get it, which nothing had named as x is counted.
/// </summary>
public static class SaidOfAllListed
{
    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            ObjectFilter { Kinds: null or { Count: 0 }, Qualifiers.Count: > 0, With: [QualifiedKind { Kind.Vocabulary: "CreatureType", Qualifiers.Count: 0, With: null } first,
                QualifiedKind { Kind: { Value: "Creature" } noun, Qualifiers: [{ Vocabulary: "CreatureType", Negated: false } last], With: null }] } filter =>
                filter with { Kinds = [noun], With = [new QualifierChoice([new Qualifier(first.Kind.Value, Vocabulary: first.Kind.Vocabulary), last], Connective.Or)] },
            LetVariable { Definition: DistinctCount { Among: Reference { Binding: null, Text: "those creatures" } } counted, Effect: Pump { Objects: ObjectSelector { Quantifier: Quantifier.All } them } } let =>
                let with { Definition = counted with { Among = them with { Binding = null } } },
            _ => node,
        })).ToList();
}
