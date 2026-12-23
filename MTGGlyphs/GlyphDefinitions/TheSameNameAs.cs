namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"The same name as a room you control".</summary>
/// <exampledoc>Promising Stairs</exampledoc>
/// <examplecapture>the same name as a room you control</examplecapture>
[Dependent]
public class TheSameNameAs : Glyph
{
    public override Nib[] Nibs => ["the same name as", Prop(Object)];

    public OneOf<ThisCreature, NamesakePermanent> Object { get; set; }
}
