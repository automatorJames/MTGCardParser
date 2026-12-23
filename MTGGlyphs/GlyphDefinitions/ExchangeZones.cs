namespace MTGGlyphs.GlyphDefinitions;

/// <summary>All the cards of one of your zones trading places with all of another: "exchange your hand and library", "exchange your graveyard and library".</summary>
/// <exampledoc>Morality Shift</exampledoc>
/// <examplecapture>exchange your graveyard and library</examplecapture>
public class ExchangeZones : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["exchange your", Prop(First), "and", Prop(Second)];

    public NonBattlefieldZone First { get; set; }

    public NonBattlefieldZone Second { get; set; }
}
