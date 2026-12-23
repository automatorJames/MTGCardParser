namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Phyrexian Unlife, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Phyrexian Unlife</exampledoc>
[Fallback]
public class PhyrexianUnlifeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as you have 0 or less life, all damage is dealt to you as though its source had infect"];

    // Read where damage is dealt: damage to you is poison counters while your life is 0 or less.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.DamageDealtAsThough("Infect", You),
        new Ir.CompareCount(new Ir.LifeTotal(You), Ir.Comparison.LessOrEqual, 0));
}
