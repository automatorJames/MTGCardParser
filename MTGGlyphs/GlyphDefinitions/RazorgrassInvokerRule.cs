namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Razorgrass Invoker, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Razorgrass Invoker</exampledoc>
/// <examplecapture>{8}: this creature and up to one other target creature each get +3/+3 until end of turn</examplecapture>
[TokenizationOrder(-1)]
public class RazorgrassInvokerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{8}: this creature and up to one other target creature each get +3/+3 until end of turn"];
}
