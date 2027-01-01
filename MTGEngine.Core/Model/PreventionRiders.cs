using MTGRulesIR.Lowering;

namespace MTGEngine.Core;

/// <summary>
/// What a prevention does with the damage it prevents, said as a sentence of its own: "prevent the next 3 damage that would
/// be dealt to target creature this turn. For each 1 damage prevented this way, put a +1/+1 counter on that creature"
/// (Test of Faith), "the next time a source of your choice would deal damage to you this turn, prevent that damage. If
/// damage is prevented this way, {this} deals that much damage to that source's controller" (Deflecting Palm). Said as a
/// step after, it was done as the spell resolved, with nothing prevented yet. It becomes what the shield does each time it
/// prevents (<see cref="PreventDamage.Then"/>), as Comeuppance's record already has it.
/// </summary>
public static class PreventionRiders
{
    public static LineRules Fold(LineRules line)
    {
        if (line.Abilities is not { Count: > 0 } abilities || !abilities.Any(a => NodeWalker.Nodes(a).Any(x => x is PreventDamage)) || !abilities.Any(a => NodeWalker.Nodes(a).Any(Prevented)))
            return line;
        var list = abilities.Select(a => (Ability)SelfReferenceRepair.Rewrite(a, Steps)).ToList();
        for (var i = 1; i < list.Count; i++)
        {
            Effect said = list[i] switch
            {
                SpellAbility own => own.Effect,
                // "At the beginning of the next end step, put a +0/+1 counter on that creature for each 1 damage prevented this way" (Sacred Boon).
                TriggeredAbility { Trigger: PhaseEvent { At.Next: true } next, If: null } later => new Delayed(next, later.Effect),
                _ => null,
            };
            if (said is null || !NodeWalker.Nodes(said).Any(Prevented) || With(list[i - 1], said) is not { } joined)
                continue;
            list[i - 1] = joined;
            list.RemoveAt(i);
            i--;
        }
        return list.Count == abilities.Count && list.Zip(abilities).All(x => ReferenceEquals(x.First, x.Second)) ? line : line with { Abilities = list };
    }

    /// <summary>Whether a node speaks of the damage prevented "this way".</summary>
    static bool Prevented(IrNode node) =>
        node is AmountThisWay { Kind: "DamagePrevented" } or DamageOrLifeTotal { Unit: "Damage", Change: "Prevented", When: "ThisWay" } or WasAffectedThisWay { Action: "Prevented" };

    /// <summary>The same said as steps of one effect, and the condition of what a "prevent that damage" already does next.</summary>
    static IrNode Steps(IrNode node)
    {
        // ("Prevent that damage. The source's controller draws cards equal to the damage prevented this way", Swans of Bryn Argoll: who that is, is known then only.)
        if (node is Replacement { Instead: Sequence { Steps: [PreventDamage first, _, ..] parts } } replacement
            && parts.Any(x => NodeWalker.Nodes(x).Any(n => n is WasAffectedThisWay { Action: "Prevented" } or Reference { Binding: null, Text: "the source" or "that source" })))
            return replacement with { Instead = new Sequence([first, .. parts.Skip(1).Select(x => About(x, SourceOf(replacement)))]) };
        if (node is not Sequence { Steps: var steps })
            return node;
        for (var i = 1; i < steps.Count; i++)
            if (NodeWalker.Nodes(steps[i]).Any(Prevented) && With(steps[i - 1], steps[i]) is { } joined)
            {
                List<Effect> left = [.. steps.Take(i - 1), joined, .. steps.Skip(i + 1)];
                return left.Count == 1 ? left[0] : Steps(new Sequence(left));
            }
        return node;
    }

    static Ability With(Ability ability, Effect said) =>
        ability switch
        {
            SpellAbility own when With(own.Effect, said) is { } effect => own with { Effect = effect },
            ReplacementAbility own when With(own.Effect, said) is { } effect => own with { Effect = effect },
            ActivatedAbility own when With(own.Effect, said) is { } effect => own with { Effect = effect },
            TriggeredAbility own when With(own.Effect, said) is { } effect => own with { Effect = effect },
            Mode own when With(own.Effect, said) is { } effect => own with { Effect = effect },
            _ => null,
        };

    /// <summary>The prevention with <paramref name="said"/> as what follows it; null for any other effect. (A "prevent" with no duration is a part of a replacement, which keeps its own steps.)</summary>
    static Effect With(Effect effect, Effect said) =>
        effect switch
        {
            PreventDamage { Duration: not null, Then: null } prevent => prevent with { Then = About(said, (prevent.Source as ObjectSelector)?.Binding) },
            LetVariable let when With(let.Effect, said) is { } inner => let with { Effect = inner },
            Replacement { Would: WouldHappen { What: DealDamage }, Instead: PreventDamage prevent } replacement =>
                replacement with { Instead = new Sequence([prevent, About(said, SourceOf(replacement))]) },
            Sequence { Steps: { Count: > 0 } steps } when With(steps[^1], said) is { } last => new Sequence([.. steps.Take(steps.Count - 1), last]),
            _ => null,
        };

    static string SourceOf(Replacement replacement) =>
        ((replacement.Would as WouldHappen)?.What as DealDamage)?.Source is ObjectSelector { Binding: { } source } ? source : ((replacement.Would as WouldHappen)?.Subject as ObjectSelector)?.Binding;

    /// <summary>What is said, of the damage just prevented: "if damage is prevented this way" is so, and "that source" is what would have dealt it.</summary>
    static Effect About(Effect said, string source) =>
        (Effect)SelfReferenceRepair.Rewrite(said, node => node switch
        {
            Reference { Text: "that source" or "the source" } => Dealer("that source"),
            Reference { Binding: { } named } when named == source => Dealer("that source"),
            Conditional { If: WasAffectedThisWay { Action: "Prevented", Object: ObjectSelector { Filter: { } damage } }, Then: { } then, Else: null } =>
                damage.With?.OfType<Related>().FirstOrDefault(x => x.Relation == Relation.DealtDamageBy) is not { To: ObjectSelector { Filter.Qualifiers: { Count: > 0 } qualities } } ? then
                    // "If damage from a red source is prevented this way" (Honorable Passage).
                    : new Conditional(new ObjectIs(Dealer("that source"), qualities.Select(q => new Term(q.Quality, q.Vocabulary)).ToList(), Tense: "Is"), then),
            _ => node,
        });

    static Reference Dealer(string text) => new(Game.DealerBinding, text);
}
