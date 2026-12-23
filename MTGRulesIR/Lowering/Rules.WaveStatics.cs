namespace MTGRulesIR.Lowering;

/// <summary>
/// Grammar added in the wave-1 statics pass (costs, conditions and other non-trigger sentences) that needed lowering rules of its own.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterWaveStatics()
    {
        // "There are thirty or more counters among artifacts and creatures you control": every counter of the group's
        // members together, as "the number of counters among …" counts them.
        Rule<G.CountersAmongCondition>((g, ctx) =>
            new CompareCount(
                new CountOf(new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("counter")], Qualifiers: g.CounterType is { } type ? [Q(PatternOf(type), "CounterKind")] : null,
                    With: [new Related(Relation.On, LowerAs<Selector>(g.Group, ctx))]))),
                Comparison.GreaterOrEqual,
                g.Count.GetResolvedValue() switch
                {
                    G.AtLeastCount atLeast => LowerAs<Quantity>(atLeast.Count, ctx),
                    G.AtLeastQuantity atLeast => LowerAs<Quantity>(atLeast.Count, ctx),
                    _ => null,
                }));
        // "You control three or more lands with the same name", "you control at least two creatures that share a creature
        // type": the most of them that have one name (or creature type, or color) in common.
        Rule<G.ControlsSharingCondition>((g, ctx) =>
            new CompareCount(
                new MostInCommon(new ObjectSelector(Quantifier.All, FilterOf(ctx, kinds: g.Kind, qualifiers: g.Qualifiers) with { Controller = new Controlled(Player(g.Player), "Control") }), g.Sharing.ToString()),
                Comparison.GreaterOrEqual,
                g.Count.GetResolvedValue() switch
                {
                    G.AtLeastCount atLeast => LowerAs<Quantity>(atLeast.Count, ctx),
                    G.AtLeastQuantity atLeast => LowerAs<Quantity>(atLeast.Count, ctx),
                    _ => null,
                }));
        // "This creature is enchanted by exactly two auras", "… by three or more auras": the auras attached to it.
        Rule<G.EnchantedByCount>((g, ctx) =>
        {
            var auras = new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [new Term("Aura", "EnchantmentType")], With: [new Related(Relation.AttachedTo, LowerAs<Selector>(g.Holder, ctx))]));
            return g.Count.GetResolvedValue() switch
            {
                G.AtLeastCount atLeast => new CountCondition(auras, Comparison.GreaterOrEqual, LowerAs<Quantity>(atLeast.Count, ctx)),
                G.Quantity count => new CountCondition(auras, g.Exactly == true ? Comparison.Equal : Comparison.GreaterOrEqual, QuantityOf(count)),
                _ => (Condition)Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.EnchantedByCount)),
            };
        });
        // "This creature can block an additional creature each combat as long as you're the monarch": as WhileConditionStatic
        // with the condition last.
        Rule<G.WhileConditionAfter>((g, ctx) =>
            new StaticAbility((Effect)WithSubject(ctx, g.Subject, () => LowerAs<Effect>(g.Predicate, ctx)), LowerAs<Condition>(g.Condition, ctx)));
        // "For each {e} you've paid or lost this turn", "if you've paid or lost four or more {e} this turn": the controller's
        // energy that went down this turn (Quantities).
        Rule<G.EnergyPaidOrLost>((g, ctx) => new Special("EnergyPaidOrLostThisTurn"));
        Rule<G.EnergyPaidOrLostCondition>((g, ctx) =>
            new CompareCount(new Special("EnergyPaidOrLostThisTurn"), Comparison.GreaterOrEqual, LowerAs<Quantity>(g.Count.Count, ctx)));
        // "Each creature you control with a mana ability" (Filters, AbilityPresence).
        // "Artifacts without mana abilities": negated.
        Rule<G.WithManaAbility>((g, ctx) => Q("ManaAbility", "AbilityPresence", negated: ctx.TextOf(g)?.StartsWith("without") == true));
        // "Spend this mana only on costs that contain {x}" (ManaPayment.CostWithX).
        Rule<G.SpendOnlyOnXCosts>((g, ctx) => new ManaRestriction("OnlyFor", [new Playable("PayCostWithX", null)]));
        // "Creatures you control and creature cards in your graveyard": both groups as one.
        Rule<G.PermanentsAndCards>((g, ctx) => new Union([LowerAs<Selector>(g.Permanents, ctx), LowerAs<Selector>(g.Cards, ctx)]));
        // "Two or more equipment are attached to it": the Auras or Equipment of that kind attached to the permanent.
        Rule<G.AttachedCountCondition>((g, ctx) =>
            new CountCondition(
                new ObjectSelector(Quantifier.All, FilterOf(ctx, kinds: g.Kind) with { With = [new Related(Relation.AttachedTo, LowerAs<Selector>(g.Holder, ctx))] }),
                Comparison.GreaterOrEqual,
                g.Count.GetResolvedValue() switch
                {
                    G.AtLeastCount atLeast => LowerAs<Quantity>(atLeast.Count, ctx),
                    G.AtLeastQuantity atLeast => LowerAs<Quantity>(atLeast.Count, ctx),
                    _ => null,
                }));
    }
}
