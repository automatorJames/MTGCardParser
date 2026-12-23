namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Charmed Pendant, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Charmed Pendant</exampledoc>
[Fallback]
public class CharmedPendantRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for example, if the card's mana cost is {3}{u}{u}{b}, you add {u}{u}{b}"];

    // {T}, mill a card: add mana for each colored mana symbol in the milled card's mana cost. Activate only as an instant.
    public Ir.IrNode Means => new Ir.ActivationLimits([new("InstantSpeed")]);
}
