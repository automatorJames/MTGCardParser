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
    }
}
