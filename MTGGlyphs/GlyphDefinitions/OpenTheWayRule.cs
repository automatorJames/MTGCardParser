namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Open the Way, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Open the Way</exampledoc>
[Fallback]
public class OpenTheWayRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["x can't be greater than the number of players in the game"];

    // X is at most the number of players in the game.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.LetVariable(
            Steps(),
            "X",
            new Ir.Bound(new Ir.CountOf(Player(Ir.PlayerKind.EachPlayer)), Ir.Comparison.LessOrEqual)));
}
