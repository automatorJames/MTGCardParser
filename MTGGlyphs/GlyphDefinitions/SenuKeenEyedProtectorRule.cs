namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Senu, Keen-Eyed Protector, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Senu, Keen-Eyed Protector</exampledoc>
/// <examplecapture>{t}, exile senu: you gain 2 life and scry 2</examplecapture>
[TokenizationOrder(-1)]
public class SenuKeenEyedProtectorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}, exile senu: you gain 2 life and scry 2"];
}
