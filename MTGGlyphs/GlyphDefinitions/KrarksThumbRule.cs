namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Krark's Thumb, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Krark's Thumb</exampledoc>
[Fallback]
public class KrarksThumbRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you would flip a coin, instead flip two coins and ignore one"];

    // A standing replacement of the flip: two coins for one, the flipper keeping the one they like (FlipCoin.Ignored), read where coins are flipped.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(new Ir.WouldHappen(You, new Ir.FlipCoin(You)), new Ir.Instead(new Ir.FlipCoin(You, 1))));
}
