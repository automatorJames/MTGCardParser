namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of The Serpent Society, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>The Serpent Society</exampledoc>
[Fallback]
public class TheSerpentSocietyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["ward—get five poison counters"];

    public Ir.IrNode Means => new Ir.KeywordLine([new("Ward", Cost: new Ir.ActionCost(new Ir.PutCounters(You, new("poison", 5))))]);
}
