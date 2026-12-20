namespace MTGRulesIR.Lowering;

/// <summary>
/// Planechase-only text, which the game (two-player, without a planar deck) has no use for: the will of the planeswalkers
/// vote and its outcomes, and "you may planeswalk". They lower to nothing, so the line is covered and the rest of the card
/// plays as printed.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterPlanechase()
    {
        Rule<G.WillOfThePlaneswalkers>((g, ctx) => null);
        Rule<G.PlanechaseVoteOutcome>((g, ctx) => null);
        Rule<G.MayPlaneswalk>((g, ctx) => null);
    }
}
