namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wand of Wonder, held whole with what it means.</summary>
/// <exampledoc>Wand of Wonder</exampledoc>
[WholeLine]
public class WandOfWonderSecondLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["1—9 | x is one"];

    // One opponent: one card is exiled, so x is never short.
    public Ir.IrNode Means => Nothing;
}
