using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "It" that had fallen to the card the words stand on, or to the wrong one of two, where the sentence just named another.
/// "Exile target creature or Equipment card … from your graveyard. Create a token that's a copy of it" (Nahiri, the Unforgiving): the card
/// exiled. "Until end of turn, target creature gains '…' and it can't be blocked this turn" (Blitzball Stadium): that creature. "Create a
/// token that's a copy of this creature, except it has haste …. Exile it at end of combat" (Mirage Phalanx): the token. "If you discard a
/// land card this way, put it from your graveyard onto the battlefield" (Silvan Reveler): the land. "Whenever a creature of the chosen color
/// deals damage to you or a white creature you control, this deals that much damage to that creature" (Mangara's Equity): the one that dealt
/// it. "Exile up to one target creature …. Enchanted creature becomes a copy of that creature" (Secret Invasion): not of itself.
/// "Whenever equipped creature attacks, choose up to one target creature. That creature can't be blocked this turn and has base power and
/// toughness 1/1" (Atomic Microsizer): the one chosen. "Counter target spell. If the amount of mana spent to cast that spell …" (Unravel): the one countered.
/// "Whenever a creature … dies, create a … token and exile that card" (Wight): the card of the one that died, as a token is no card.
/// </summary>
public static class NotTheCardItself
{
    static readonly Regex _fromYourGraveyard = new(@"\bif you discard an? [^.]*?card this way, put it from your graveyard\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        var copyOfIt = text.Contains("a copy of it", StringComparison.OrdinalIgnoreCase);
        var discarded = _fromYourGraveyard.IsMatch(text);
        var spells = abilities.SelectMany(NodeWalker.Nodes).OfType<ObjectSelector>().Where(x => x is { Quantifier: Quantifier.Target, Binding: not null }).Select(x => (x.Binding, Kind: x.Filter?.Kinds is [{ } kind] ? kind.Value : null)).Distinct().ToList();
        return abilities.Select(ability =>
        {
            if (ability is TriggeredAbility { Trigger: EffectEvent { Effect: DealDamage { Source: ObjectSelector { Binding: { } dealer }, Portions: { } hits } } } struck
                && hits.SelectMany(NodeWalker.Nodes).OfType<ObjectSelector>().Select(x => x.Binding).Where(x => x is not null).ToHashSet() is { Count: > 0 } hurt)
                ability = struck with { Effect = (Effect)SelfReferenceRepair.Rewrite(struck.Effect, node => node is DealDamage { Portions: [{ Amount: Special { Kind: "ThatMuch" }, To: Reference { Binding: { } to, Text: "that creature" } back } only] } dealt && hurt.Contains(to)
                    ? dealt with { Portions = [only with { To = back with { Binding = dealer } }] } : node) };
            var worn = ability is TriggeredAbility { Trigger: ObjectEvent { Subject: ObjectSelector { Quantifier: Quantifier.Attached, Binding: { } bearer } } } ? bearer : null;
            return (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
            {
                TriggeredAbility { Trigger: ObjectEvent { Subject: ObjectSelector { Binding: { } dead }, Events: ["Dies"] }, Effect: Sequence { Steps: [CreateTokens made, Exile { Objects: ObjectSelector { Quantifier: Quantifier.Those, Filter: null or { Kinds: null, Qualifiers: null, With: null } } } exile] } } dies
                    when text.Contains("token and exile that card", StringComparison.OrdinalIgnoreCase) =>
                    dies with { Effect = new Sequence([made, exile with { Objects = new Reference(dead, "that card") }]) },
                TokenCopy { Exceptions: { } but } copy when but.Any(x => x is Pump { Objects: Self }) => copy with { Exceptions = but.Select(x => x is Pump { Objects: Self } pump ? pump with { Objects = new Reference(null, "it") } : x).ToList() },
                Lasting { Effect: Sequence { Steps: [GrantAbility { Objects: ObjectSelector { Quantifier: Quantifier.Target, Binding: { } target } } grant, CombatRestriction { Objects: Self } cant] } together } lasting =>
                    lasting with { Effect = together with { Steps = [grant, cant with { Objects = new Reference(target, "it") }] } },
                BecomeCopy { Objects: ObjectSelector { Binding: { } own }, Of: Reference { Binding: { } same, Text: "that creature" } of } copy when own == same && spells is [{ Binding: { } exiled }] => copy with { Of = of with { Binding = exiled } },
                Conditional { If: Happened { Span: "ThisWay", Event: PlayerAction { Action: "Discard" } }, Then: ChangeZone { Objects: Self } put } did when discarded =>
                    did with { Then = put with { Objects = new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], Qualifiers: [new Qualifier("DiscardedThisWay", Vocabulary: nameof(Provenance))])) } },
                AmountOfManaSpent { For: ObjectSelector { Quantifier: Quantifier.Those, Filter.Kinds: [{ Value: "Spell" }] } } spent when spells is [{ Binding: { } countered, Kind: "Spell" }] => spent with { For = new Reference(countered, "that spell") },
                Sequence { Steps: [ChooseEffect { From: [ObjectSelector { Quantifier: Quantifier.Target, Binding: { } chosen }] }, _, ..] picked } choice when worn is not null && spells.Count == 1 =>
                    choice with { Steps = [picked[0], .. picked.Skip(1).Select(x => (Effect)SelfReferenceRepair.Rewrite(x, n => n is Reference { Binding: { } to, Text: "that creature" } that && to == worn ? that with { Binding = chosen } : n))] },
                Sequence { Steps: { Count: > 1 } steps } sequence => Copied(sequence, copyOfIt, ability),
                _ => node,
            });
        }).ToList();
    }

    static Sequence Copied(Sequence sequence, bool copyOfIt, Ability ability)
    {
        var steps = sequence.Steps.ToList();
        var changed = false;
        for (var i = 0; i + 1 < steps.Count; i++)
        {
            if (copyOfIt && steps[i] is Exile { Objects: ObjectSelector { Quantifier: Quantifier.Target, Filter.Zone.Zone: "Graveyard", Binding: var name } card } exile && steps[i + 1] is CreateTokens { Token: TokenCopy { Of: Self } copy } create)
            {
                name ??= Enumerable.Range(1, 99).Select(x => $"#{x}").First(x => !NodeWalker.Nodes(ability).Any(n => n is ObjectSelector o && o.Binding == x || n is PlayerSelector p && p.Binding == x));
                steps[i] = exile with { Objects = card with { Binding = name } };
                steps[i + 1] = create with { Token = copy with { Of = new Reference(name, "it") } };
                changed = true;
            }
            // (In an ability in quotes, which the creature goes on having.)
            if (steps[i] is CreateTokens { Token: TokenCopy { Of: Self } } && steps.FindIndex(i + 1, x => x is Delayed { Effect: Exile { Objects: Self } }) is > 0 and var at)
            {
                steps[at] = ((Delayed)steps[at]) with { Effect = new Exile(new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term("Token", "TokenWord")]))) };
                changed = true;
            }
        }
        return changed ? sequence with { Steps = steps } : sequence;
    }
}
