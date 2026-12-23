namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Triskaidekaphobia, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Triskaidekaphobia</exampledoc>
[Fallback]
public class TriskaidekaphobiaRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• each player with exactly 13 life loses the game, then each player loses 1 life"];

    // A player at exactly 13 life loses; then everyone's life moves by one.
    public Ir.IrNode Means => new Ir.Mode(
        Steps(
            new Ir.GameOutcome(
                new Ir.PlayerSelector(
                    Ir.PlayerKind.EachPlayer,
                    Where: new Ir.CompareCount(new Ir.LifeTotal(new Ir.Reference(null, "who")), Ir.Comparison.Equal, 13)),
                "Lose"),
            new Ir.LoseLife(Player(Ir.PlayerKind.EachPlayer), 1)));
}
