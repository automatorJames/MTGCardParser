namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The cards each of the players spoken of exiled by the step before: "the card they exiled this way", "cards they exiled this way".</summary>
/// <exampledoc>Rocco, Street Chef</exampledoc>
/// <examplecapture>the card they exiled this way</examplecapture>
[Dependent]
public class TheyExiledThisWay : Glyph
{
    public override Nib[] Nibs => [Prop(The), Plural("card"), "they exiled this way"];

    [Optional]
    [RegexPattern("the")]
    public bool? The { get; set; }
}
