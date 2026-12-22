using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// Conditions the text asks of one card and the record asked of something else. "You may put one of those cards onto the
/// battlefield if it has the same name as a permanent" (Mitotic Manipulation): what the card picked must be, not what all seven
/// looked at are. "You may put a creature card from your hand onto the battlefield. If that card is an enchantment card, it enters
/// tapped and attacking" (Summoner's Grimoire): how it enters, not something done once it's there.
/// </summary>
public static class AskedOfThePick
{
    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            Conditional { Else: null, If: IsKind { Negated: false, Object: ObjectSelector { Quantifier: Quantifier.Those }, Qualified: { Qualifiers: null, With: { Count: > 0 } asked }, Kinds: { } kinds },
                    Then: Optional { Effect: ChangeZone { Objects: ObjectSelector { Count: Fixed { Value: 1 }, Filter: { With: { } among } picked } one } move } may }
                when kinds.All(x => x.Vocabulary == nameof(ObjectKind)) && among.Any(x => x is Related { Relation: Relation.Among }) =>
                may with { Effect = move with { Objects = one with { Filter = picked with { With = [.. among, .. asked] } } } },
            Sequence sequence => Entering(sequence),
            _ => node,
        })).ToList();

    static Sequence Entering(Sequence sequence)
    {
        for (var i = 1; i < sequence.Steps.Count; i++)
            if (sequence.Steps[i] is Conditional { Else: null, If: IsKind { Negated: false, Qualified: null, Object: ObjectSelector { Quantifier: Quantifier.Those } }, Then: EntersBattlefield { Objects: ObjectSelector { Quantifier: Quantifier.Those }, States.Count: > 0, With: null } } enters
                && Move(sequence.Steps[i - 1]) is { To.Zone: "Battlefield" } move)
            {
                var entering = move with { With = [.. move.With ?? [], enters] };
                Effect before = sequence.Steps[i - 1] is Optional may ? may with { Effect = entering } : entering;
                return sequence with { Steps = [.. sequence.Steps.Take(i - 1), before, .. sequence.Steps.Skip(i + 1)] };
            }
        return sequence;
    }

    static ChangeZone Move(Effect step) => step is Optional { Effect: ChangeZone offered } ? offered : step as ChangeZone;
}
