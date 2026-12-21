namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Devotion against a threshold, as a condition: "your devotion to white and black is less than seven" (the Theros gods, which aren't creatures until it's met), "your devotion to white and black is seven or greater".</summary>
/// <exampledoc>Athreos, God of Passage</exampledoc>
/// <examplecapture>your devotion to white and black is less than seven</examplecapture>
[Dependent]
public class DevotionThreshold : Glyph
{
    public override Nib[] Nibs => [Prop(Devotion), "is", Prop(LessThan), Prop(Threshold), Prop(OrGreater)];

    public DevotionTo Devotion { get; set; }
    [Optional]
    [RegexPattern("less than")]
    public bool? LessThan { get; set; }
    public Quantity Threshold { get; set; }
    [Optional]
    [RegexPattern("or greater")]
    public bool? OrGreater { get; set; }
}
