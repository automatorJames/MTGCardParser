namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A trigger on cards (not permanents) changing zones: "whenever one or more cards leave your graveyard, …", "whenever a creature card leaves your graveyard, …", "whenever one or more land cards are put into your graveyard from anywhere, …", "when this card is put into your graveyard from your library, …", "when {this} is put into your graveyard from your library, …".</summary>
/// <exampledoc>Willow Geist</exampledoc>
/// <examplecapture>whenever one or more cards leave your graveyard, put a +1/+1 counter on this creature</examplecapture>
// (After the triggers that name what they are about: a card is any object, "this" is a permanent first.)
[YieldsTo(typeof(PermanentEventTrigger))]
public class CardZoneTrigger : Glyph
{
    public override Nib[] Nibs => [Alt("when", "whenever"), Prop(Cards), Prop(Event), Prop(During), Prop(FirstTime), Prop(While), ",", Prop(Effect)];

    public OneOf<OneOrMoreCards, AnyCard, ThisCreature, This> Cards { get; set; }
    public CardZoneEvent Event { get; set; }
    [Optional]
    public DuringTurn During { get; set; }

    [Optional]
    [RegexPattern("for the first time each turn")]
    public bool? FirstTime { get; set; }

    [Optional]
    public WhileCondition While { get; set; }
    public DynamicGlyph Effect { get; set; }
}
