namespace MTGRulesIR.Lowering;

/// <summary>How things are with one object or player: what it was, where it is, what it has done.</summary>
public sealed partial class Lowerer
{
    void RegisterStates()
    {
        var you = new PlayerSelector(PlayerKind.You);
        // "If it entered under your control": it is still yours as the condition is asked.
        Rule<G.EnteredUnderYourControl>((g, ctx) => new Controls(you, LowerAs<Selector>(g.Permanent, ctx)));
        Rule<G.ExactNumber>((g, ctx) => QuantityOf(g.Number));
        Rule<G.CharacteristicIs>((g, ctx) =>
        {
            var measured = new CharacteristicOf(LowerAs<Selector>(g.Object, ctx), g.Characteristic.ToString());
            return g.Value.GetResolvedValue() is G.ManaValueParity parity
                ? new CompareCount(measured, ParityOf(parity), null)
                : new CompareCount(measured, Comparison.Equal, LowerAs<Quantity>(g.Value, ctx));
        });
        Rule<G.IsAttackingPlayer>((g, ctx) =>
            new ThereAre(Narrow(LowerAs<Selector>(g.Attacker, ctx), new InCombatWith(Player(g.Player), nameof(CombatRelation.Attacking)), ctx)));
        Rule<G.CardsWereExiledWith>((g, ctx) =>
            new CountCondition(
                new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind(ObjectKind.Card)], With: [new Related(Relation.ExiledWith, LowerAs<Selector>(g.Source, ctx))])),
                Comparison.GreaterOrEqual,
                g.Count.GetResolvedValue() is G.AtLeastCount least ? QuantityOf(least.Count) : new Fixed(1)));
        Rule<G.HasntDealtDamage>((g, ctx) =>
            new Not(new Happened(new ObjectEvent(LowerAs<Selector>(g.Source, ctx), [nameof(G.ThisWayAction.DealtDamage)]), null)));
        Rule<G.OpponentProtects>((g, ctx) =>
            new CountCondition(
                new ObjectSelector(Quantifier.All, new ObjectFilter(
                    Kinds: [Kind(G.CardType.Battle)],
                    Controller: new Controlled(new PlayerSelector(PlayerKind.AnyOpponent), "Protect"),
                    With: [new Related(Relation.Is, LowerAs<Selector>(g.Battle, ctx))])),
                Comparison.GreaterOrEqual,
                new Fixed(1)));
        Rule<G.IsInEitherPlace>((g, ctx) =>
        {
            var card = LowerAs<Selector>(g.Card, ctx);
            return new Or([new IsInZone(card, new ZoneRef("Graveyard", you)), new IsInZone(card, new ZoneRef("Battlefield"))]);
        });
        Rule<G.IsOnTheStack>((g, ctx) => new IsInZone(LowerAs<Selector>(g.Card, ctx), new ZoneRef("Stack")));
        Rule<G.HasCountersOfParity>((g, ctx) =>
            new CompareCount(
                new CountOf(new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind(ObjectKind.Counter)], With: [new Related(Relation.On, LowerAs<Selector>(g.Holder, ctx))]))),
                ParityOf(g.Parity),
                null));
        Rule<G.WasCastAtAll>((g, ctx) => new WasCast(LowerAs<Selector>(g.Spell, ctx), null, Negated: g.Polarity != G.PastPolarity.Was));
        Rule<G.WasAllColors>((g, ctx) =>
            new CompareCount(new CharacteristicOf(LowerAs<Selector>(g.Object, ctx), "Colors"), Comparison.GreaterOrEqual, new Fixed(5)));
        // "If you controlled a mount as you cast this spell": what you controlled then, noted as it was cast.
        Rule<G.ControlledAsCast>((g, ctx) => ControlsEach(LowerAll(g.Permanent, ctx).Select(x => x as Selector), nameof(ControlledWhen.AsCast)));
        Rule<G.ControlsBothNamed>((g, ctx) =>
            ControlsEach(ctx.TextOf(g).Split(" named ", 2)[1].Split(" and ", 2).Select(name =>
                (Selector)new ObjectSelector(Quantifier.Any, FilterOf(ctx, kinds: g.Kind) with { With = [new Named(name.Trim())] }))));
    }

    static Comparison ParityOf(G.ManaValueParity parity) => parity == G.ManaValueParity.Odd ? Comparison.Odd : Comparison.Even;

    /// <summary>Your controlling each of these: one condition, or all of them.</summary>
    static Condition ControlsEach(IEnumerable<Selector> permanents, string tense = null)
    {
        var each = permanents.Select(x => (Condition)new Controls(new PlayerSelector(PlayerKind.You), x, Tense: tense)).ToList();
        return each is [var only] ? only : new And(each);
    }
}
