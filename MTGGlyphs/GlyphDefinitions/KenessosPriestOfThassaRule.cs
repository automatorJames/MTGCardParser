namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Kenessos, Priest of Thassa, held whole with what it means.</summary>
/// <exampledoc>Kenessos, Priest of Thassa</exampledoc>
[Fallback]
public class KenessosPriestOfThassaRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you would scry a number of cards, scry that many cards plus one instead"];

    // Each scry looks at one card more.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.KeywordActionBonus("Scry", 1));
}
