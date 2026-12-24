namespace MTGRulesIR.Lowering;

/// <summary>
/// The eleventh round: unleash's blocking rule, "that player or that planeswalker's controller", plural cards, riders
/// on what an effect affected ("creatures destroyed this way can't be regenerated"), losing all abilities and
/// becoming something, removing counters and sacrificing as one cost, a card being in a zone, sharing a trait,
/// several kinds of spells cast, unattaching, repeated actions, counted cards, each card in a zone, several mana
/// symbols spent, "it's a … in addition to its other types", several counter placements, totals of a
/// characteristic, and players who would gain or lose life. Overload's "change target to each" lowers to nothing: the
/// engine doesn't need it; "x can't be 0" is read from the line's text (XNotZero).
/// </summary>
public sealed partial class Lowerer
{
    void RegisterRoundEleven()
    {
        // Text the engine doesn't need, or that is read elsewhere (XNotZero).
        Rule<G.XCantBeZero>((g, ctx) => null);
        Rule<G.ChangeTargetToEach>((g, ctx) => null);

        Rule<G.UnleashCantBlock>((g, ctx) =>
            new CombatRestriction(new Self(), ["Block"], If: new HasCountersCondition(new Self(), new CounterSpec("+1/+1", null))));

        // Selectors.
        Rule<G.ThatPlayerOrPlaneswalkersController>((g, ctx) =>
            new Union([new PlayerSelector(PlayerKind.ThatPlayer), new PlayerSelector(PlayerKind.ControllerOf, new Reference(null, "that planeswalker"))], Connective.Or));
        Rule<G.PluralCards>((g, ctx) => new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")])));
        Rule<G.CountedCards>((g, ctx) =>
            new ObjectSelector(Quantifier.Count, FilterOf(ctx, qualifiers: g.Qualifiers) with { Kinds = [Kind("card")] }, Count: LowerAs<Quantity>(g.Count, ctx)));
        Rule<G.EachCardInZone>((g, ctx) => LowerAs<Selector>(g.Cards, ctx) is ObjectSelector cards ? cards with { Quantifier = Quantifier.Each } : LowerAs<Selector>(g.Cards, ctx));
        Rule<G.SpellKindsCast>((g, ctx) =>
        {
            var caster = g.Caster is null ? null : Lower(g.Caster, ctx) as Predicate;
            List<Selector> kinds = [];
            foreach (var kind in g.Kinds.Items)
            {
                var filter = FilterOf(ctx, qualifiers: kind.Qualifiers) with { Kinds = [Kind("spell")] };
                kinds.Add(new ObjectSelector(Quantifier.All, caster is null ? filter : filter with { With = [.. filter.With ?? [], caster] }));
            }
            return kinds.Count == 1 ? kinds[0] : new Union(kinds, Connective.Or);
        });

        // Effects.
        Rule<G.ThisWayRider>((g, ctx) => WithSubject(ctx, g.Affected, () => Lower(g.Predicate, ctx)));
        Rule<G.LosesAbilitiesAndBecomes>((g, ctx) =>
            new Sequence([new LoseAllAbilities(ctx.Subject ?? new Self()), LowerAs<Effect>(g.Becomes, ctx)]));
        // "Unattach all equipment from target creature": those attached to it, not every equipment there is.
        Rule<G.Unattach>((g, ctx) =>
            new Attach(g.From is { } from && LowerAs<Selector>(from.Holder, ctx) is { } holder
                ? Narrow(LowerAs<Selector>(g.Attachment, ctx), Relation.AttachedTo, holder)
                : LowerAs<Selector>(g.Attachment, ctx), null));
        Rule<G.RepeatedAction>((g, ctx) =>
            LastRepeated(LowerAs<Effect>(g.Action, ctx), g.Times switch
            {
                G.CopyRepetition.Twice => new Fixed(2),
                G.CopyRepetition.ThreeTimes => new Fixed(3),
                G.CopyRepetition.FourTimes => new Fixed(4),
                G.CopyRepetition.XTimes => new Variable("X"),
                G.CopyRepetition.ThatManyTimes => new Special("ThatMany"),
                _ => new Fixed(1),
            }));
        // "Choose an instant or sorcery card exiled this way and copy it three times": chosen once.
        static Effect LastRepeated(Effect done, Quantity times) => done switch
        {
            Sequence several when several.Steps[^1] is CopySpell { Times: null } copy => several with { Steps = [.. several.Steps.SkipLast(1), copy with { Times = times }] },
            _ => new ForEachOf(done, times),
        };
        Rule<G.PlaceSeveralCounters>((g, ctx) =>
        {
            List<Effect> steps = [];
            foreach (var placement in g.Placements.Items)
            {
                if (Lower(placement.Counters, ctx) is not CounterSpec counters)
                    return Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.PlaceSeveralCounters));
                var objects = LowerAs<Selector>(placement.Place.Permanent, ctx);
                steps.Add(g.Action == G.CounterAction.Remove ? new RemoveCounters(objects, counters) : new PutCounters(objects, counters));
            }
            return new Sequence(steps);
        });
        // "Put a +1/+1 counter, a reach counter, and a deathtouch counter on target creature": each kind on the one place, those
        // after the first on what the first went on.
        Rule<G.PlaceCounterKinds>((g, ctx) =>
        {
            var objects = LowerAs<Selector>(g.Place, ctx);
            var again = objects is ObjectSelector { Binding: { } binding } ? new Reference(binding, "that permanent") : objects;
            List<Effect> steps = [];
            foreach (var kind in g.Kinds.Items)
            {
                if (Lower(kind, ctx) is not CounterSpec counters)
                    return Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.PlaceCounterKinds));
                steps.Add(new PutCounters(steps.Count == 0 ? objects : again, counters));
            }
            return new Sequence(steps);
        });
        Rule<G.TheyAreOfType>((g, ctx) => AlsoOfType(g.Kind, g.Duration, ctx.Subject ?? new Reference(null, "they"), g, ctx));
        Rule<G.ItIsOfType>((g, ctx) => AlsoOfType(g.Kind, g.Duration, ctx.Subject ?? new Reference(null, "it"), g, ctx));
        // "It's a skeleton in addition to its other types", "they're black zombies in addition to their other colors and types".
        IrNode AlsoOfType(object said, G.EffectDuration duration, Selector subject, object g, LoweringContext ctx)
        {
            var kind = Lower(said, ctx);
            // "It's a 1/1 spirit creature with flying in addition to its other types."
            if (kind is TokenSpec { Power: not null } described)
                return AnimateOf(described, subject, true, DurationOf(Lower(duration, ctx)));
            var aspects = kind switch
            {
                Term term => [term],
                TokenSpec { Colors: null, Keywords: null, Abilities: null, Types: { } types } spec => [.. (spec.Subtypes ?? []).Select(x => new Term(x, nameof(G.CreatureType))), .. types.Select(x => new Term(x, nameof(G.CardType)))],
                QualifiedKind qualified => [qualified.Kind, .. qualified.Qualifiers.Select(q => new Term(q.Quality, q.Vocabulary))],
                ObjectSelector { Filter.Kinds: { } kinds } => kinds.ToList(),
                _ => null,
            };
            if (aspects is null)
                return Opaque(typeof(Effect), ctx.TextOf(g), g.GetType().Name);
            return new BecomesAspect(subject, aspects, InAddition: true, Duration: DurationOf(Lower(duration, ctx)));
        }

        // Costs: "remove three study counters from this and sacrifice it".
        Rule<G.CountersAndSacrificeCost>((g, ctx) => new Sequence([LowerAs<Effect>(g.Remove, ctx), LowerAs<Effect>(g.SacrificeOrReturn, ctx)]));

        // Conditions.
        Rule<G.CardInZoneCondition>((g, ctx) =>
            new ThereAre(new ObjectSelector(Quantifier.Any, FilterOf(ctx, qualifiers: g.Cards.Qualifiers, narrowing: [g.With], zone: g.Zone) with { Kinds = [Kind("card")] })));
        Rule<G.SharesTraitCondition>((g, ctx) =>
            new IsKind(LowerAs<Selector>(g.Object, ctx), [Kind("card"), Kind("spell"), Kind("permanent")],
                Qualified: new ObjectFilter(With: [new SharesCharacteristic(g.Trait.ToString(), LowerAs<Selector>(g.Other, ctx))])));

        // Events: "if you would gain life".
        Rule<G.WouldGainOrLoseLife>((g, ctx) =>
        {
            var player = LowerAs<Selector>(g.Player, ctx);
            return new WouldHappen(player, g.GainOrLose == G.GainOrLose.Gain ? new GainLife(player, new Special("ThatMuch")) : new LoseLife(player, new Special("ThatMuch")));
        });

        // Quantities: "the total power of creatures you control".
        // (The group's "other" is a word the glyph doesn't keep: "the total mana value of other permanents you control".)
        Rule<G.TotalOf>((g, ctx) => new TotalOf(LowerAs<Selector>(g.Group, ctx) is ObjectSelector { Other: false } group && ctx.TextOf(g)?.Contains(" of other ") == true
            ? group with { Other = true } : LowerAs<Selector>(g.Group, ctx), g.Characteristic.ToString()));
    }
}
