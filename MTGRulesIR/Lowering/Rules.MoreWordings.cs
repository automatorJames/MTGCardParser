namespace MTGRulesIR.Lowering;

/// <summary>Wordings that several cards share and no rule read: coins and dice counted, cards in piles, what happens to a spell as it resolves, eminence, and hexproof looked past.</summary>
public sealed partial class Lowerer
{
    void RegisterMoreWordings()
    {
        // Coins and dice.
        Rule<G.FlipCoins>((g, ctx) => new FlipCoin(Actor(ctx), Count: QuantityOf(g.Count)));
        Rule<G.RollSidedDice>((g, ctx) => new RollDice(Actor(ctx), QuantityOf(g.Count), (int)g.Sides));

        // Piles. Nobody knows the order of cards exiled face down, so there is nothing to shuffle.
        Rule<G.ShuffleThePile>((g, ctx) => new Sequence([]));
        Rule<G.LookAndSeparate>((g, ctx) => 
        {
            var separate = LowerAs<Effect>(g.Separate, ctx);
            // "Them" are the cards looked at, and whoever looks separates them (an opponent, unless it's you).
            if (separate is SeparateIntoPiles piles)
                separate = piles with { Objects = new Reference(null, "them"), By = Actor(ctx) is PlayerSelector { Kind: PlayerKind.You } you ? you : null };
            return new Sequence([LowerAs<Effect>(g.Look, ctx), separate]);
        });

        Rule<G.MovedAsItResolves>((g, ctx) => Lower(g.Moving, ctx) is Exile exile
            ? new Replacement(new ObjectEvent(new Reference(null, "that spell"), ["ResolvesIntoGraveyard"]), exile with { Objects = new Reference(null, "it") })
            : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.MovedAsItResolves)));

        // Said of the modes the sentence before it has chosen (see the rule for ChooseOne).
        Rule<G.ModesTargetDifferentPlayers>((g, ctx) => null);
        Rule<G.MayChooseModes>((g, ctx) => g.Count == G.ModeCount.Two
            ? new ChooseModes("NoneOrTwo", DifferentPlayers: ModesApart(ctx))
            : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.MayChooseModes)));

        // Marked here, and put in the words of what comes before it by DoTheSame.
        Rule<G.OpponentsDoTheSame>((g, ctx) => new OpaqueEffect(ctx.TextOf(g), DoTheSame.Mark));
    }

    /// <summary>"∞ — at the beginning of your upkeep, …": only once it's harnessed.</summary>
    static Ability WhileHarnessed(Ability ability, string text)
    {
        var harnessed = new ObjectIs(new Self(), [new Term("Harnessed", "PermanentDesignation")], Tense: "Is");
        return ability switch
        {
            TriggeredAbility { If: null } triggered => triggered with { If = harnessed },
            StaticAbility { While: null } fixedly => fixedly with { While = harnessed },
            _ => new OpaqueAbility(text, "WhileHarnessed"),
        };
    }

    /// <summary>"Each mode must target a different player."</summary>
    static bool? ModesApart(LoweringContext ctx) => ctx.Line.SourceText?.FormattedText?.Contains("each mode must target a different player") == true ? true : null;
}
