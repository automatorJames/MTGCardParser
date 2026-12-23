namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Whose something has been all this turn, after what it is: "target non-wall creature the active player has controlled continuously since the beginning of the turn".</summary>
/// <exampledoc>Nettling Imp</exampledoc>
/// <examplecapture>the active player has controlled continuously since the beginning of the turn</examplecapture>
[Dependent]
public class HeldSinceTurnBegan : Glyph
{
    public override Nib[] Nibs => [Prop(Holder), Pattern("ha(?:s|ve)"), "controlled continuously since the beginning of the turn"];

    public WhichPlayer Holder { get; set; }
}
