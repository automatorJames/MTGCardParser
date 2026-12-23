namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Cards in exile by the counters on them: "cards in exile with brain counters on them", "cards you own in exile with cage counters on them".</summary>
/// <exampledoc>Mairsil, the Pretender</exampledoc>
/// <examplecapture>cards you own in exile with cage counters on them</examplecapture>
[Dependent]
public class CountedCardsInExile : Glyph
{
    public override Nib[] Nibs => [Prop(Cards), Prop(YouOwn), "in exile with", Prop(Counter), "counters on them"];

    public OneOf<QualifiedCards, CardsNoun?> Cards { get; set; }
    [RegexPattern("you own")]
    public bool YouOwn { get; set; }
    public CounterType Counter { get; set; }
}

