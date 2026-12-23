namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Where a spell a player may cast is, when it is not simply one of their own zones: "from that player's graveyard", "from a graveyard" (<see cref="FromZone"/>), "from among cards exiled with kaho" (<see cref="FromAmongExiledWith"/>), "from among cards in exile with page counters on them" (<see cref="FromAmongCardsInZone"/>).</summary>
/// <exampledoc>Sorcerous Squall</exampledoc>
/// <examplecapture>from that player's graveyard</examplecapture>
[Dependent]
public class CastableFrom : GlyphOneOf
{
    public FromAmongExiledWith AmongExiledWith { get; set; }
    public FromAmongCardsInZone AmongInZone { get; set; }
    public FromZone Zone { get; set; }
}
