namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Berserker's Frenzy, held whole with what it means.</summary>
/// <exampledoc>Berserker's Frenzy</exampledoc>
[WholeLine]
public class BerserkersFrenzyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["cast this spell only before combat or during combat before blockers are declared"];

    public Ir.IrNode Means => new Ir.ActivationLimits([new("Before", new("DeclareBlockersStep"))], true);
}
