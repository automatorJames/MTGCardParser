namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Relic of Sauron, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Relic of Sauron</exampledoc>
/// <examplecapture>{t}: add two mana in any combination of {u}, {b}, and/or {r}</examplecapture>
[TokenizationOrder(-1)]
public class RelicOfSauronRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: add two mana in any combination of {u}, {b}, and/or {r}"];
}
