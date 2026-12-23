namespace MTGRulesIR.Lowering;

/// <summary>What objects become, are still or are no longer; phases added to a turn; and what mana gives the spell it is spent on.</summary>
public sealed partial class Lowerer
{
    void RegisterBecoming()
    {
        Rule<G.BaseStatsBecome>((g, ctx) =>
        {
            var objects = g.Of is { } of ? LowerAs<Selector>(of.Objects, ctx) : g.Whose.GetResolvedValue() is G.DefiniteArticle ? null : LowerAs<Selector>(g.Whose, ctx);
            var stats = objects is null ? null : g.Value.GetResolvedValue() switch
            {
                G.PowerToughness both when g.Stat == G.PowerAndOrToughness.PowerAndToughness => new StatsMod(QuantityOf(both.Power), QuantityOf(both.Toughness)),
                G.StatsOfObject same => StatsFrom(g.Stat, same.Stat, LowerAs<Selector>(same.Object, ctx)),
                G.EqualTo equal => StatsEach(g.Stat, LowerAs<Quantity>(equal, ctx)),
                _ => null,
            };
            return stats is null
                ? Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.BaseStatsBecome))
                : new Pump(objects, BaseStats: stats, Duration: DurationOf(Lower(g.Duration, ctx)));
        });
        Rule<G.HaveBaseStatsBecome>((g, ctx) => Lower(g.Change, ctx));
        Rule<G.AreStillLands>((g, ctx) =>
        {
            List<IrNode> other = [];
            var animate = new Animate(
                ctx.Subject ?? new Self(),
                QuantityOf(g.Stats.Power),
                QuantityOf(g.Stats.Toughness),
                OrNull(Terms(g.Colors, ctx, other)),
                g.Subtypes is null ? null : OrNull(Terms(g.Subtypes.Items, ctx, other)),
                OrNull(Terms(g.Types.Items, ctx, other)),
                Still: g.Kept.ToString());
            return other.Count > 0 ? Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.AreStillLands)) : animate;
        });
        Rule<G.IsNoLonger>((g, ctx) => NoLonger(ctx.Subject ?? new Self(), g.Aspect, ctx, g));
        Rule<G.ItsNoLonger>((g, ctx) => NoLonger(ctx.Subject ?? LowerAs<Selector>(g.It, ctx), g.Aspect, ctx, g));
        Rule<G.ManaSpentOn>((g, ctx) => new ManaSpentRider(LowerAs<Selector>(g.Spell, ctx), LowerAs<Effect>(g.Effect, ctx), Any: g.Any));
        Rule<G.FirstPhaseOfTurn>((g, ctx) => new ItsPhase(new PhaseRef(g.Phase.ToString()), First: true));
        Rule<G.AtThatCombat>((g, ctx) => new Delayed(new PhaseEvent(new PhaseRef(nameof(G.Phase.CombatPhase), "Beginning", Next: true)), LowerAs<Effect>(g.Effect, ctx)));
    }

    Effect NoLonger(Selector objects, G.CardAspect aspect, LoweringContext ctx, Glyph glyph) =>
        Lower(aspect, ctx) is Term term
            ? new BecomesAspect(objects, [term], Negated: true)
            : (Effect)Opaque(typeof(Effect), ctx.TextOf(glyph), glyph.GetType().Name);

    /// <summary>"Base power and toughness become equal to that creature's power and toughness": each to the like of it; "… to its power" is that for both.</summary>
    static StatsMod StatsFrom(G.PowerAndOrToughness changed, G.PowerAndOrToughness taken, Selector from)
    {
        var power = new CharacteristicOf(from, nameof(G.Characteristic.Power));
        var toughness = new CharacteristicOf(from, nameof(G.Characteristic.Toughness));
        return taken switch
        {
            G.PowerAndOrToughness.PowerAndToughness when changed == G.PowerAndOrToughness.PowerAndToughness => new StatsMod(power, toughness),
            G.PowerAndOrToughness.Power => StatsEach(changed, power),
            G.PowerAndOrToughness.Toughness => StatsEach(changed, toughness),
            _ => null,
        };
    }

    static StatsMod StatsEach(G.PowerAndOrToughness changed, Quantity amount) =>
        amount is null or IOpaque ? null : changed switch
        {
            G.PowerAndOrToughness.Power => new StatsMod(amount, null),
            G.PowerAndOrToughness.Toughness => new StatsMod(null, amount),
            G.PowerAndOrToughness.PowerAndToughness => new StatsMod(amount, amount),
            _ => null,
        };
}
