namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The mana cost of an object named earlier: "its mana cost", "the sacrificed creature's mana cost".</summary>
/// <exampledoc>Light from Within</exampledoc>
/// <examplecapture>its mana cost</examplecapture>
[Dependent]
public class OwnManaCost : Glyph
{
    public override Nib[] Nibs => [Prop(Whose), "mana cost"];

    public OneOf<Its, ObjectPossessive> Whose { get; set; }
}
