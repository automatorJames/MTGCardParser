namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Something happening to a permanent, as one of the events of an <see cref="EitherTrigger"/>: "a creature attacks", "another nontoken human you control dies", "an artifact card is put into your graveyard from anywhere". Tried late: "a land is tapped for mana" and the like have glyphs of their own.</summary>
/// <exampledoc>Norin the Wary</exampledoc>
/// <examplecapture>a creature attacks</examplecapture>
[Dependent]
[YieldsTo(typeof(PermanentTappedForMana))]
public class PermanentDoes : Glyph
{
    public override Nib[] Nibs => [Prop(Subject), Prop(Event), Prop(Under)];

    public OneOf<ThisOrAnother, PermanentPhrase, IndefinitePermanent, OneOrMorePermanents, AnyCard, OneOrMoreCards> Subject { get; set; }

    public OneOf<BecomesTargetOf, CombatEncounter, PermanentEvent?, PutIntoGraveyardEvent, CardZoneEvent?, ManyOf<PermanentEvent?>> Event { get; set; }

    [Optional]
    public UnderControlOf Under { get; set; }
}
