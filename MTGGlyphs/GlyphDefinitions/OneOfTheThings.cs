namespace MTGGlyphs.GlyphDefinitions;

/// <summary>One of the two of <see cref="ThingsTogether"/>.</summary>
/// <exampledoc>Suspend Aggression</exampledoc>
/// <examplecapture>the top card of your library</examplecapture>
[Dependent]
[YieldsTo(typeof(AllCardsFromZone), typeof(CardAtRandom))]
public class OneOfTheThings : GlyphOneOf
{
    public TopCardsOfLibrary TopCards { get; set; }

    public TopCardOfLibrary TopCard { get; set; }

    public WholeGraveyard WholeGraveyard { get; set; }

    public TargetCardInZone TargetCardInZone { get; set; }

    public IndefiniteCardInZone IndefiniteCardInZone { get; set; }

    public CountedCardsInZone CountedCardsInZone { get; set; }

    public AllPermanents AllPermanents { get; set; }

    public SpecificTarget SpecificTarget { get; set; }

    public ThisCreature ThisCreature { get; set; }

    public This This { get; set; }

    public ThatCard ThatCard { get; set; }

    public ThatCardPhrase ThatCardPhrase { get; set; }

    public HandledObject HandledObject { get; set; }

    public IndefinitePermanent IndefinitePermanent { get; set; }
    public It It { get; set; }
}
