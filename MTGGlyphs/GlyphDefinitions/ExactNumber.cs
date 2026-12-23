namespace MTGGlyphs.GlyphDefinitions;

/// <summary>One number and no other: "exactly 20", "2".</summary>
/// <exampledoc>Amalia Benavides Aguirre</exampledoc>
/// <examplecapture>exactly 20</examplecapture>
[Dependent]
public class ExactNumber : Glyph
{
    public override Nib[] Nibs => [Opt("exactly"), Prop(Number)];

    public Quantity Number { get; set; }
}
