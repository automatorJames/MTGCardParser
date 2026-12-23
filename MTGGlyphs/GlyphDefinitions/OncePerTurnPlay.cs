namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A permission to play or cast one card a turn from among several kinds or from cards told apart: "once during each of your turns, you may play a historic land or cast a historic permanent spell from your graveyard", "… cast a spell from among cards in your graveyard that were milled this turn".</summary>
/// <exampledoc>Kagha, Shadow Archdruid</exampledoc>
/// <examplecapture>once during each of your turns, you may play a land or cast a permanent spell from among cards in your graveyard that were put there from your library this turn</examplecapture>
public class OncePerTurnPlay : Glyph
{
    public override Nib[] Nibs => ["once during each of your turns, you may", Prop(Plays), "from", Prop(Source), Prop(Free)];

    public OneOf<ManyOf<OnePlay>, OnePlay> Plays { get; set; }

    public OneOf<PlayersZone, AmongNew, AmongThem> Source { get; set; }

    [Optional]
    [RegexPattern("without paying its mana cost")]
    public bool? Free { get; set; }
}
