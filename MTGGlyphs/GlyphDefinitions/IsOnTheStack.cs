namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card on the stack: "as long as {this} is on the stack, …".</summary>
/// <exampledoc>Kaervek's Torch</exampledoc>
/// <examplecapture>{this} is on the stack</examplecapture>
[Dependent]
public class IsOnTheStack : Glyph
{
    public override Nib[] Nibs => [Prop(Card), "is on the stack"];

    public This Card { get; set; }
}
