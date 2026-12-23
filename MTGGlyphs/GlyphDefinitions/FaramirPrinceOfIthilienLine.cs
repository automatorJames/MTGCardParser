namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Faramir, Prince of Ithilien, held whole with what it means.</summary>
/// <exampledoc>Faramir, Prince of Ithilien</exampledoc>
[WholeLine]
public class FaramirPrinceOfIthilienLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, choose an opponent. at the beginning of that player's next end step, you draw a card if they didn't attack you that turn. otherwise, create three 1/1 white human soldier creature tokens"];

    // The one opponent's next end step.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        new Ir.Delayed(
            new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.EachOpponent), true)),
            new Ir.Conditional(
                new Ir.Happened(new Ir.PlayerAction(Player(Ir.PlayerKind.EachOpponent), "AttackedYou"), "ThisTurn"),
                new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Human", "Soldier"], ["White"], 1, 1), 3),
                new Ir.Draw(You, 1))));
}
