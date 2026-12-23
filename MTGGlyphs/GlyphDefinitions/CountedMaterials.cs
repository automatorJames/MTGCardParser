namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What a card is crafted with, by its number: "one or more", "two that share a card type", "six artifacts".</summary>
/// <exampledoc>Eye of Ojer Taq</exampledoc>
/// <examplecapture>two that share a card type</examplecapture>
[Dependent]
public class CountedMaterials : Glyph
{
    public override Nib[] Nibs => [Pattern("(?:one|two|three|four|five|six)(?: or more)?"), Prop(ShareAType)];

    [RegexPattern("that share a card type")]
    public bool ShareAType { get; set; }
}
