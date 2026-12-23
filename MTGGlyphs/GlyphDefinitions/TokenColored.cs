namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A token's colors said after it: "a 3/3 kavu creature token with trample that's all colors", "that are red, green, and white".</summary>
/// <exampledoc>Jared Carthalion</exampledoc>
/// <examplecapture>that's all colors</examplecapture>
[Dependent]
public class TokenColored : Glyph
{
    public override Nib[] Nibs => [Alt("that's", "that are"), Prop(Colors)];

    public OneOf<SetColor?, ManyOf<ManaColor>> Colors { get; set; }
}
