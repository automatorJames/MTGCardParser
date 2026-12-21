namespace MTGRulesIR.Lowering;

/// <summary>
/// Lowering for the second wave of timing and one-shot trigger sentences: what you did this turn, and the like.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterMoment()
    {
        // "The number of nontoken creatures you had enter the battlefield under your control this turn", "the number of tokens you
        // created this turn": each one that entered under your control this turn (a token you create enters under your control),
        // counted as the engine counts "that entered the battlefield under your control this turn".
        Rule<G.EnteredUnderYouThisTurn>((g, ctx) =>
            new Satisfying(new Happened(new ObjectEvent(null, [nameof(G.PastPermanentEvent.Entered)], UnderControlOf: new PlayerSelector(PlayerKind.You)), nameof(G.TurnSpan.ThisTurn))));
        // "The number of zombies you control or the number of zombie cards in your graveyard, whichever is greater."
        // "Each opponent gets a number of rad counters equal to its power."
        Rule<G.GetsCountersEqualTo>((g, ctx) => new PutCounters(ctx.Subject ?? new Self(), new CounterSpec(PatternOf(g.Kind), LowerAs<Quantity>(g.Count, ctx))));
        // "With base power and toughness 2/2" (both), "with base power 1", "with base power or toughness 1 or less" (either).
        Rule<G.HavingBaseStats>((g, ctx) =>
        {
            var match = System.Text.RegularExpressions.Regex.Match(ctx.TextOf(g) ?? "", @"(\d+)(?:/(\d+))?");
            var comparison = g.OrLess == true ? Comparison.LessOrEqual : Comparison.Equal;
            var first = new Fixed(int.Parse(match.Groups[1].Value));
            return (g.Stat, match.Groups[2].Success) switch
            {
                (G.PowerAndOrToughness.PowerAndToughness, true) => new ObjectFilter(With: [
                    new CharacteristicBound(["BasePower"], first, comparison),
                    new CharacteristicBound(["BaseToughness"], new Fixed(int.Parse(match.Groups[2].Value)), comparison)]),
                (G.PowerAndOrToughness.Power, false) => new ObjectFilter(With: [new CharacteristicBound(["BasePower"], first, comparison)]),
                (G.PowerAndOrToughness.Toughness, false) => new ObjectFilter(With: [new CharacteristicBound(["BaseToughness"], first, comparison)]),
                (G.PowerAndOrToughness.PowerOrToughness, false) => new ObjectFilter(With: [new CharacteristicBound(["BasePower", "BaseToughness"], first, comparison)]),
                _ => Opaque(typeof(Predicate), ctx.TextOf(g), nameof(G.HavingBaseStats)),
            };
        });
        Rule<G.GreaterOfAmounts>((g, ctx) => new Arithmetic(LowerAs<Quantity>(g.First, ctx), "Max", LowerAs<Quantity>(g.Second, ctx)));
    }
}
