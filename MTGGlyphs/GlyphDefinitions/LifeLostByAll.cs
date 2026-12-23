namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The life lost by every player: "the total life lost by all players this turn".</summary>
/// <exampledoc>Tainted Sigil</exampledoc>
/// <examplecapture>the total life lost by all players this turn</examplecapture>
[Dependent]
public class LifeLostByAll : Glyph
{
    public override Nib[] Nibs => ["the total life lost by all players this turn"];

}
