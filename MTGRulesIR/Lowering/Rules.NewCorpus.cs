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
    }
}
