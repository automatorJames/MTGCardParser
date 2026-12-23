namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ozai, the Phoenix King, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ozai, the Phoenix King</exampledoc>
[Fallback]
public class OzaiThePhoenixKingRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["ozai has flying and indestructible as long as you have six or more unspent mana"];

    // Unspent mana is what is in the pool (UnspentMana).
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(ThisCard, Keywords: [new("Flying"), new("Indestructible")]),
        new Ir.CompareCount(new Ir.UnspentMana(You), Ir.Comparison.GreaterOrEqual, 6));
}
