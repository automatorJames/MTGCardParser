namespace MTGRulesIR.Lowering;

/// <summary>
/// Grammar added for the cards new to the corpus (2026-12-19) that needed lowering rules of its own.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterNewCorpus()
    {
        // "Only if you've been attacked this step" (the Portal fogs): two-player, so an opponent controls an attacking creature.
        Rule<G.BeenAttacked>((g, ctx) =>
            new Controls(new PlayerSelector(PlayerKind.AnyOpponent), new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Qualifiers: [new Qualifier("Attacking", Vocabulary: "CombatState")]))));
        // "Enters with a number of +1/+1 counters on it equal to the amount of mana spent to cast it": counters it enters with, counted after.
        Rule<G.EntersWithNumberOfCounters>((g, ctx) =>
            new PutCounters(null, new CounterSpec(PatternOf(g.Kind), LowerAs<Quantity>(g.Amount, ctx), g.Additional)));
        // Walker tokens' reminder text: the token is spelled out where it's created (see PredefinedTokens).
        Rule<G.WalkerReminder>((g, ctx) => null);
        // "Unless you have two or more opponents" (the Battlebond lands): never, two-player, but counted rather than assumed.
        Rule<G.MultipleOpponents>((g, ctx) => new CompareCount(new CountOf(new PlayerSelector(PlayerKind.EachOpponent)), Comparison.GreaterOrEqual, new Fixed(2)));
        // "Once during each of your turns, you may cast a creature spell from your graveyard": a standing permission during your
        // turns and its once-each-turn limit, the limit read by the engine from the ability after the permission.
        Rule<G.OncePerTurnCast>((g, ctx) =>
        {
            var you = new PlayerSelector(PlayerKind.You);
            ZoneRef from = g.Spell.From?.GetResolvedValue() switch
            {
                G.CastFrom.Graveyard => new ZoneRef(nameof(Zone.Graveyard), you),
                G.CastFrom.Hand => new ZoneRef(nameof(Zone.Hand), you),
                G.CastFrom.Exile => new ZoneRef(nameof(Zone.Exile)),
                _ => null,
            };
            if (from is null || Lower(g.Spell, ctx) is not ObjectSelector { Filter: var filter } spell)
                return Opaque(typeof(Ability), ctx.TextOf(g), nameof(G.OncePerTurnCast));
            // Where it's cast from is the permission's zone, not a quality of the spell.
            var qualifiers = filter.Qualifiers?.Where(x => x.Vocabulary != nameof(G.CastFrom)).ToList();
            var what = spell with { Quantifier = Quantifier.Any, Count = null, UpTo = false, Filter = filter with { Qualifiers = qualifiers is { Count: > 0 } ? qualifiers : null } };
            var cost = g.Using?.GetResolvedValue() switch
            {
                G.ByPayingInstead instead => LowerAs<Cost>(instead, ctx),
                G.AdditionalCastPayment additional => LowerAs<Cost>(additional.Payment, ctx),
                _ => null,
            };
            return new AbilityGroup([
                new StaticAbility(new MayPlayFrom(you, [new Playable(nameof(G.PlayVerb.Cast), what)], from, g.Free == true, cost, new DuringPhase(new PhaseRef("Turn", Whose: you)))),
                new ActivationLimits([new Timing(nameof(TimingKind.OnceEachTurn))], ForCasting: true),
            ]);
        });
        // "Whenever an opponent draws a card except the first one they draw in each of their draw steps" after "when this creature enters and".
        Rule<G.DrawTriggerEvent>((g, ctx) =>
        {
            var player = Lower(g.Player, ctx) as Selector ?? new PlayerSelector(PlayerKind.AnyPlayer);
            return new EffectEvent(new Draw(player, new Fixed(1), ExceptFirstDraw: g.ExceptFirst is null ? null : true));
        });
    }
}
