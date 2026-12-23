namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The cards an earlier step drew, as something counted: "for each card drawn this way", "the number of cards they drew this way".</summary>
/// <exampledoc>Ancient Excavation</exampledoc>
/// <examplecapture>card drawn this way</examplecapture>
[Dependent]
public class CardsDrawnThisWay : Glyph
{
    public override Nib[] Nibs => [Pattern("cards? (?:drawn|(?:you|they|that player) drew)"), "this way"];

}
