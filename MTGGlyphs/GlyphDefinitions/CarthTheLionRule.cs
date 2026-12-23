namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Carth the Lion, held whole with what it means.</summary>
/// <exampledoc>Carth the Lion</exampledoc>
[Fallback]
public class CarthTheLionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["planeswalkers' loyalty abilities you activate cost an additional [+1] to activate"];

    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.CostModification(null, new(["[+1]"]), "More", "ActivateLoyalty"));
}
