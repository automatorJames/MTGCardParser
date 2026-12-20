namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Feroz, Ulgrotha's Warden, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Feroz, Ulgrotha's Warden</exampledoc>
/// <examplecapture>[−7]: create a feroz's ban token</examplecapture>
[TokenizationOrder(-1)]
public class FerozUlgrothasWardenRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−7]: create a feroz's ban token"];
}
