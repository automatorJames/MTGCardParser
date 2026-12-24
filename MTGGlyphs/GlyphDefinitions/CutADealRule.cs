namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Cut a Deal, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Cut a Deal</exampledoc>
/// <examplecapture>each opponent draws a card, then you draw a card for each opponent who drew a card this way</examplecapture>
[Fallback]
public class CutADealRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each opponent draws a card, then you draw a card for each opponent who drew a card this way"];

    // One opponent in a two-player game: one card if they drew any.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Draw(Player(Ir.PlayerKind.EachOpponent), 1),
            new Ir.Conditional(new Ir.CompareCount(new Ir.Special("ThatMany"), Ir.Comparison.GreaterOrEqual, 1), new Ir.Draw(You, 1))));
}
