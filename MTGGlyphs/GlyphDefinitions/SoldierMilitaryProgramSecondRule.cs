namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of SOLDIER Military Program, held whole with what it means.</summary>
/// <exampledoc>SOLDIER Military Program</exampledoc>
[Fallback]
public class SoldierMilitaryProgramSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you control a commander, you may choose both instead"];

    // With no commander, always one (as Jeska's Will).
    public Ir.IrNode Means => Nothing;
}
