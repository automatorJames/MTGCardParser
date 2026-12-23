namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Everlasting Torment, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Everlasting Torment</exampledoc>
[Fallback]
public class EverlastingTormentRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["all damage is dealt as though its source had wither"];

    // Read where damage is dealt: every source's damage to a creature is -1/-1 counters.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.DamageDealtAsThough("Wither"));
}
