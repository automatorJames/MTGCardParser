namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Bane's Contingency, held whole with what it means.</summary>
/// <exampledoc>Bane's Contingency</exampledoc>
[Fallback]
public class BanesContingencyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if that spell targets a commander you control, instead counter that spell, scry 2, then draw a card"];

    // Without a commander: read as "counter target spell.".
    public Ir.IrNode Means => Nothing;
}
