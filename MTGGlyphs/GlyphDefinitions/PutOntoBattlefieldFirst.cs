namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Putting cards onto the battlefield with the destination first, as Oracle words it when the cards are a long phrase: "put onto the battlefield under your control all creature cards in all graveyards that were put there from the battlefield this turn". The "put" sibling of ReturnToZoneFirst.</summary>
/// <exampledoc>Thrilling Encore</exampledoc>
/// <examplecapture>put onto the battlefield under your control all creature cards in all graveyards that were put there from the battlefield this turn</examplecapture>
public class PutOntoBattlefieldFirst : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["put", Prop(Destination), Prop(Moved)];

    public ToTheBattlefieldUnderControl Destination { get; set; }
    public AllCardsFromZone Moved { get; set; }
}
