namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Devour of something other than creatures: "devour food 3", "devour artifact 1" (sacrifice any number of that kind as it enters).</summary>
/// <exampledoc>Feasting Hobbit</exampledoc>
/// <examplecapture>devour food 3</examplecapture>
[Dependent]
public class DevourKind : Glyph
{
    public override Nib[] Nibs => ["devour", Prop(Devoured), Prop(Amount)];

    public DevouredKind Devoured { get; set; }
    public Quantity Amount { get; set; }
}
