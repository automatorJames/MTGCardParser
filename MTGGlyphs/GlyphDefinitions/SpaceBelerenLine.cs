namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Space Beleren, held whole with what it means.</summary>
/// <exampledoc>Space Beleren</exampledoc>
[WholeLine]
public class SpaceBelerenLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["space sculptor (", Nib.This, " divides the battlefield into alpha, beta, and gamma sectors. if a creature isn't assigned to a sector, its controller assigns it to one. opponents assign first"];

    public override Joiner Joiner => Joiner.None;

    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.SpaceSculptor());
}
