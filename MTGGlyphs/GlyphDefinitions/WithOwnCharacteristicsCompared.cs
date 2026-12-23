namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Two characteristics of one object compared: "with power equal to its toughness", "with power greater than its base power".</summary>
/// <exampledoc>Kutzil, Malamet Exemplar</exampledoc>
/// <examplecapture>with power greater than its base power</examplecapture>
[Dependent]
public class WithOwnCharacteristicsCompared : Glyph
{
    public override Nib[] Nibs => [Alt("with", "that each have"), Prop(Characteristic), Prop(How), Pattern("(?:its|their)"), Prop(Base), Prop(Other)];

    public Characteristic Characteristic { get; set; }
    public OwnComparison How { get; set; }
    [RegexPattern("base")]
    public bool Base { get; set; }
    public Characteristic Other { get; set; }
}
