namespace MTGRulesIR.Lowering;

/// <summary>Wordings that several cards share and no rule read: coins and dice counted, cards in piles, what happens to a spell as it resolves, eminence, and hexproof looked past.</summary>
public sealed partial class Lowerer
{
    void RegisterMoreWordings()
    {
        // Coins and dice.
        Rule<G.FlipCoins>((g, ctx) => new FlipCoin(Actor(ctx), Count: QuantityOf(g.Count)));
        Rule<G.RollSidedDice>((g, ctx) => new RollDice(Actor(ctx), QuantityOf(g.Count), (int)g.Sides));
    }
}
