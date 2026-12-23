namespace MTGGlyphs.GlyphDefinitions;

/// <summary>This permanent untapping or leaving your control: "this creature becomes untapped or you lose control of this creature".</summary>
/// <exampledoc>Coffin Queen</exampledoc>
/// <examplecapture>this creature becomes untapped or you lose control of this creature</examplecapture>
[Dependent]
public class UntapsOrIsLost : Glyph
{
    public override Nib[] Nibs => [Prop(This), "becomes untapped or", Prop(Lost)];

    public ThisCreature This { get; set; }

    public ControlIsLost Lost { get; set; }
}
