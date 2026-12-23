namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wand of Wonder, held whole with what it means.</summary>
/// <exampledoc>Wand of Wonder</exampledoc>
[WholeLine]
public class WandOfWonderThirdLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["10—19 | x is two"];

    // One opponent: one card is exiled, so x is never short.
    public Ir.IrNode Means => Nothing;
}
