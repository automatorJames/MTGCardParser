namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Promising Stairs, held whole with what it means.</summary>
/// <exampledoc>Promising Stairs</exampledoc>
[Fallback]
public class PromisingStairsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you win the game if there are eight or more different names among unlocked doors of rooms you control"];

    // Surveil, then win with eight door names.
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.CompareCount(
            new Ir.UnlockedDoors(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([PermanentSubtype.Room], Controller: YouControl)),
                true),
            Ir.Comparison.GreaterOrEqual,
            8),
        new Ir.GameOutcome(You, "Win"));
}
