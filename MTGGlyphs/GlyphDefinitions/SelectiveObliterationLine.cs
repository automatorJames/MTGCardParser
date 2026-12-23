namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Selective Obliteration, held whole with what it means.</summary>
/// <exampledoc>Selective Obliteration</exampledoc>
[WholeLine]
public class SelectiveObliterationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player chooses a color. then exile each permanent unless it's colorless or it's only the color its controller chose"];

    public Ir.IrNode Means => new Ir.SpellAbility(new Ir.ExileAllButChosenColors());
}
