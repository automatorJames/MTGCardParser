namespace MTGGlyphs.GlyphDefinitions;

/// <summary>All the cards of a hand: "the cards from their hand", "the cards in your hand".</summary>
/// <exampledoc>Head Games</exampledoc>
/// <examplecapture>the cards from their hand</examplecapture>
[Dependent]
public class CardsOfHand : Glyph
{
    public override Nib[] Nibs => ["the cards", Alt("from", "in"), Prop(Zone)];

    public PlayersZone Zone { get; set; }
}
