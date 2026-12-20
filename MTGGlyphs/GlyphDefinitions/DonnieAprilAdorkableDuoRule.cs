namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Donnie &amp; April, Adorkable Duo, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Donnie &amp; April, Adorkable Duo</exampledoc>
/// <examplecapture>when donnie &amp; april enter, choose one or both</examplecapture>
[TokenizationOrder(-1)]
public class DonnieAprilAdorkableDuoRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when donnie & april enter, choose one or both"];
}
