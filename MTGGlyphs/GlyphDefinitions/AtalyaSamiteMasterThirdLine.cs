namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Atalya, Samite Master, held whole with what it means.</summary>
/// <exampledoc>Atalya, Samite Master</exampledoc>
[WholeLine]
public class AtalyaSamiteMasterThirdLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• you gain x life. spend only white mana on x"];

    // The mode; its "spend only white mana on x" is the cost line's.
    public Ir.IrNode Means => new Ir.Mode(new Ir.GainLife(You, new Ir.Variable("X")));
}
