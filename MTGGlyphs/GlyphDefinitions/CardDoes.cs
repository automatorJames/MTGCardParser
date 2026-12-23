namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Cards changing zones, as one of the events of a trigger: "a desert card is put into your graveyard from your hand or library", "one or more other cards are put into exile from anywhere".</summary>
/// <exampledoc>Desert Warfare</exampledoc>
/// <examplecapture>a desert card is put into your graveyard from your hand or library</examplecapture>
[Dependent]
public class CardDoes : Glyph
{
    public override Nib[] Nibs => [Prop(Cards), Prop(Event)];

    public OneOf<OneOrMoreCards, AnyCard> Cards { get; set; }
    public CardZoneEvent Event { get; set; }
}
