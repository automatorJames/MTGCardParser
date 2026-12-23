namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"Of target human you control", "of other creatures you control": whose, said after what it is.</summary>
/// <exampledoc>Exuberant Wolfbear</exampledoc>
/// <examplecapture>of target human you control</examplecapture>
[Dependent]
public class OfObjects : Glyph
{
    public override Nib[] Nibs => ["of", Prop(Objects)];

    public Subject Objects { get; set; }
}
