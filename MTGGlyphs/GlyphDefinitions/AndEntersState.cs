namespace MTGGlyphs.GlyphDefinitions;

/// <summary>How token copies enter, said after what they copy: "and that's tapped and attacking", "and that are tapped and attacking".</summary>
/// <exampledoc>Flamerush Rider</exampledoc>
/// <examplecapture>and that's tapped and attacking</examplecapture>
[Dependent]
public class AndEntersState : Glyph
{
    public override Nib[] Nibs => [Alt("and that's", "and that are"), Prop(State)];

    public EntryState State { get; set; }
}
