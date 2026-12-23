namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Dathon and Picard at El-Adrel, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Dathon and Picard at El-Adrel</exampledoc>
/// <examplecapture>• temba, his arms wide — target creature gets +3/+3 and gains trample until end of turn</examplecapture>
[TokenizationOrder(-9)]
public class DathonAndPicardAtElAdrelRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• temba, his arms wide — target creature gets +3/+3 and gains trample until end of turn"];
}
