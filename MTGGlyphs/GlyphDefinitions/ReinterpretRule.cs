namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Reinterpret, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Reinterpret</exampledoc>
/// <examplecapture>you may cast a spell with equal or lesser mana value from your hand without paying its mana cost</examplecapture>
[TokenizationOrder(-1)]
public class ReinterpretRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may cast a spell with equal or lesser mana value from your hand without paying its mana cost"];
}
