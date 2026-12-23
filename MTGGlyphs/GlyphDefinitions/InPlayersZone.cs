namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Where a card is: "in your graveyard", "from your graveyard".</summary>
/// <exampledoc>Deadbridge Chant</exampledoc>
/// <examplecapture>in your graveyard</examplecapture>
[Dependent]
public class InPlayersZone : Glyph
{
    public override Nib[] Nibs => [Alt("in", "from"), Prop(Zone)];

    public PlayersZone Zone { get; set; }
}
