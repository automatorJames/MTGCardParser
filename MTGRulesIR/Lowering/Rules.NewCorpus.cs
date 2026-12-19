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
    }
}
