using MTGEngine.Core;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Heuristics;

/// <summary>
/// An instant, a sorcery or an ability that acts on attacking or blocking creatures in general and on nothing else, used while there are none:
/// Search cast Sandstorm ("1 damage to each attacking creature") in the opponent's beginning of combat, before attackers were declared.
/// </summary>
public static class FightersOnly
{
    /// <summary>Whether the action would do nothing but that, and no creature it would act on is in the fight: one of an opponent's where it harms, anyone's where it helps.</summary>
    public static bool ForNothing(GameState state, PlayerId me, LegalAction action)
    {
        switch (action)
        {
            case CastSpell cast when Restraint.Arriving(state, action).Face is { } face && (face.IsInstant || face.IsSorcery):
                return Idle(state, me, cast.Card, face.Abilities.Select(x => x is LabeledAbility labeled ? labeled.Ability : x).OfType<SpellAbility>().Select(x => x.Effect)) == true;
            case ActivateAbility use when state.Object(use.Source) is { } source && Characteristics.AbilitiesOf(state, source) is var abilities && use.Index >= 0 && use.Index < abilities.Count:
                return (abilities[use.Index] switch { ActivatedAbility a => a, ZoneAbility z => z.Ability as ActivatedAbility, _ => null })?.Effect is { } effect && Idle(state, me, use.Source, effect) == true;
            default:
                return false;
        }
    }

    /// <summary>Of several effects: one that does something is enough to make it worthwhile; those that say nothing by themselves don't count.</summary>
    static bool? Idle(GameState state, PlayerId me, ObjectId source, IEnumerable<Effect> effects)
    {
        bool? idle = null;
        foreach (var effect in effects)
            switch (Idle(state, me, source, effect))
            {
                case false:
                    return false;
                case true:
                    idle = true;
                    break;
            }
        return idle;
    }

    /// <summary>True: acts on creatures in the fight alone, and there are none. False: does something, or may. Null: nothing by itself (a cost, a word on what was acted on).</summary>
    static bool? Idle(GameState state, PlayerId me, ObjectId source, Effect effect)
    {
        bool? On(Selector objects) => objects switch
        {
            // ("Those creatures don't untap": what the step before it named.)
            Reference => null,
            ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each } all => NoneOf(state, me, source, all.Filter, Harms(effect)),
            _ => false,
        };
        return effect switch
        {
            Sequence { Steps: var steps } => Idle(state, me, source, steps),
            ChoiceOf { Options: var options } => Idle(state, me, source, options),
            Lasting { Effect: var inner } => Idle(state, me, source, inner),
            Instead { Effect: var inner } => Idle(state, me, source, inner),
            Optional { Effect: var inner } => Idle(state, me, source, inner),
            UnlessPaid { Effect: var inner } => Idle(state, me, source, inner),
            LetVariable { Effect: var inner } => Idle(state, me, source, inner),
            Conditional { Then: AlternativeCostOffer, Else: null } or CostModification or CantBeRegenerated => null,
            Conditional { Then: var then, Else: var otherwise } => Idle(state, me, source, otherwise is null ? [then] : [then, otherwise]),
            ForEachOf { Count: CountOf { Of: ObjectSelector counted } } => NoneOf(state, me, source, counted.Filter, Harms(effect)),
            // "That player may search their library for that many basic land cards" (Settle the Wreckage): nothing of ours.
            SearchLibrary { Searcher: Reference } => null,
            DealDamage { Divided: null, Portions: { Count: > 0 } portions } => portions.Select(x => Ours(x.To) ? null : On(x.To)).Aggregate((bool?)null, (a, b) => a == false || b == false ? false : a ?? b),
            // "Target player sacrifices an attacking creature of their choice" (Dispense Justice).
            Sacrifice { Player: not PlayerSelector { Kind: PlayerKind.You }, Objects: ObjectSelector given } => NoneOf(state, me, source, given.Filter, true),
            Destroy x => On(x.Objects),
            Exile x => On(x.Objects),
            Tap x => On(x.Objects),
            Untap x => On(x.Objects),
            DoesntUntap x => On(x.Objects),
            ChangeZone x => On(x.Objects),
            Pump x => On(x.Objects),
            PutCounters x => On(x.Objects),
            LoseAllAbilities x => On(x.Objects),
            GrantAbility x => On(x.Objects),
            GainControl x => On(x.Objects),
            _ => false,
        };
    }

    /// <summary>Whether the filter asks for creatures in the fight and none on the battlefield is one; false for a filter that asks for no such thing.</summary>
    static bool NoneOf(GameState state, PlayerId me, ObjectId source, ObjectFilter filter, bool theirs)
    {
        if (filter is not { Zone: null } || !NodeWalker.Nodes(filter).Any(x => x is InCombatWith or Qualifier { Vocabulary: "CombatState", Negated: false }))
            return false;
        // (Whoever "target player" will be.)
        var wanted = filter.Controller is { Player: PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent } } ? filter with { Controller = null } : filter;
        return !state.Battlefield.Any(x => (x.Attacking || x.Blocking is not null) && !(theirs && x.Controller == me) && Filters.Matches(state, wanted, x, me, source));
    }

    /// <summary>Whether what's done is no good to the creature it's done to.</summary>
    static bool Harms(Effect effect) => NodeWalker.Nodes(effect).Any(x => x switch
    {
        Destroy or Exile or DealDamage or Tap or DoesntUntap or ChangeZone or Sacrifice or LoseAllAbilities or GainControl => true,
        Pump pump => pump.Remove || pump.Power is { } power && CardRoles.Negative(power) || pump.Toughness is { } toughness && CardRoles.Negative(toughness),
        PutCounters put => put.Counters?.Kind?.StartsWith('-') == true,
        _ => false,
    });

    /// <summary>"… and 1 damage to you and each creature you control" (Hail Storm): a price, not what it's cast for.</summary>
    static bool Ours(Selector to) => to switch
    {
        PlayerSelector { Kind: PlayerKind.You } => true,
        ObjectSelector { Filter.Controller: { Player: PlayerSelector { Kind: PlayerKind.You }, Negated: false } } => true,
        Union { Members: { Count: > 0 } members } => members.All(Ours),
        _ => false,
    };
}
