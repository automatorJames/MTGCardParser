namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Stunning Reversal, held whole with what it means.</summary>
/// <exampledoc>Stunning Reversal</exampledoc>
[Fallback]
public class StunningReversalRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the next time you would lose the game this turn, instead draw seven cards and your life total becomes 1"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Lasting(
            new Ir.Replacement(
                new Ir.WouldHappen(You, new Ir.GameOutcome(You, "Lose")),
                new Ir.Instead(Steps(new Ir.Draw(You, 7), new Ir.SetLifeTotal(You, 1))),
                NextTime: true),
            new Ir.ThisTurn()));
}
