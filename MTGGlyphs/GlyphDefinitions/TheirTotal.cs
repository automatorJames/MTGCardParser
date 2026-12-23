namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A characteristic of the objects just named, summed: "their total power".</summary>
/// <exampledoc>Kylox, Visionary Inventor</exampledoc>
/// <examplecapture>their total power</examplecapture>
[Dependent]
public class TheirTotal : Glyph
{
    public override Nib[] Nibs => ["their total", Prop(Characteristic)];

    public Characteristic Characteristic { get; set; }
}
