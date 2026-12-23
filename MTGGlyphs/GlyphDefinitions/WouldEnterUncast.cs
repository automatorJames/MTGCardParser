namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A creature about to enter without having been cast: "a nontoken creature would enter and it wasn't cast".</summary>
/// <exampledoc>Containment Priest</exampledoc>
/// <examplecapture>a nontoken creature would enter and it wasn't cast</examplecapture>
[Dependent]
public class WouldEnterUncast : Glyph
{
    public override Nib[] Nibs => [Prop(Entering), "would enter and it wasn't cast"];

    public IndefinitePermanent Entering { get; set; }
}
