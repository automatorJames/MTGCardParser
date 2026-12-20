namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Whether a player is the monarch: "you're the monarch", "you're not the monarch", "an opponent is the monarch", "defending player is the monarch", "there is no monarch".</summary>
/// <exampledoc>Palace Jailer</exampledoc>
/// <examplecapture>you're the monarch</examplecapture>
public class IsTheMonarch : Glyph
{
    public override Nib[] Nibs => [Prop(Who), "monarch"];

    public MonarchHolder Who { get; set; }
}
