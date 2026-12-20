namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Gahiji, Honored One, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Gahiji, Honored One</exampledoc>
/// <examplecapture>whenever a creature attacks one of your opponents or a planeswalker an opponent controls, that creature gets +2/+0 until end of turn</examplecapture>
[TokenizationOrder(-1)]
public class GahijiHonoredOneRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature attacks one of your opponents or a planeswalker an opponent controls, that creature gets +2/+0 until end of turn"];
}
