namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What is done where the condition of the sentence before fails, said as "if it doesn't" rather than "otherwise": "put that card into your hand if it has the chosen name. if it doesn't, scry 1".</summary>
/// <exampledoc>Weatherlight Compleated</exampledoc>
/// <examplecapture>if it doesn't, scry 1</examplecapture>
public class IfItDoesnt : Glyph
{
    public override Nib[] Nibs => ["if it doesn't,", Prop(Effect)];

    public DynamicGlyph Effect { get; set; }
}
