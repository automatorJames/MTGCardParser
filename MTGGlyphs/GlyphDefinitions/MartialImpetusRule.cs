namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Martial Impetus, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Martial Impetus</exampledoc>
/// <examplecapture>whenever enchanted creature attacks, each other creature that's attacking one of your opponents gets +1/+1 until end of turn</examplecapture>
[TokenizationOrder(-9)]
public class MartialImpetusRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever enchanted creature attacks, each other creature that's attacking one of your opponents gets +1/+1 until end of turn"];
}
