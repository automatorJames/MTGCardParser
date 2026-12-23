namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Soulgorger Orgg, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Soulgorger Orgg</exampledoc>
[Dependent]
public class SoulgorgerOrggEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you lose all but 1 life"];

    // 'all but 1' as life total minus 1.
    public Ir.IrNode Means => Steps(
        new Ir.LoseLife(You, new Ir.Arithmetic(new Ir.LifeTotal(You), "Minus", 1)),
        new Ir.NoteNumber(new Ir.Special("ThatMuch")));
}
