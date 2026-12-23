namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What creatures spoken of before have in all: "those creatures have total power 8 or greater".</summary>
/// <exampledoc>Ultra Magnus, Armored Carrier // Ultra Magnus, Tactician</exampledoc>
/// <examplecapture>those creatures have total power 8 or greater</examplecapture>
[Dependent]
public class ThoseHaveTotal : Glyph
{
    public override Nib[] Nibs => ["those creatures have total", Prop(Characteristic), Prop(Quantity), "or greater"];

    public Characteristic Characteristic { get; set; }

    public Quantity Quantity { get; set; }
}
