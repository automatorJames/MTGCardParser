namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player named before and every permanent of a kind, as one damage recipient: "that player and each creature that player controls".</summary>
/// <exampledoc>Cerebral Eruption</exampledoc>
/// <examplecapture>that player and each creature that player controls</examplecapture>
[Dependent]
public class PlayerAndEach : Glyph
{
    public override Nib[] Nibs => [Prop(Player), "and", Prop(Each)];

    public PlayerReference Player { get; set; }
    public EachPermanents Each { get; set; }
}
