namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Damage beyond what was lethal, dealt to the creature's controller: "excess damage is dealt to that creature's controller instead".</summary>
/// <exampledoc>Flame Spill</exampledoc>
/// <examplecapture>excess damage is dealt to that creature's controller instead</examplecapture>
public class ExcessGoesToController : Glyph
{
    public override Nib[] Nibs => ["excess damage is dealt to", Prop(Whose), "controller instead"];

    public ObjectPossessive Whose { get; set; }
}
