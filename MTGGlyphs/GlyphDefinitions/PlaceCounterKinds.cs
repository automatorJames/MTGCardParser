namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Counters of several kinds put on one place: "put a +1/+1 counter, a reach counter, and a deathtouch counter on target creature", "put a flying counter and a lifelink counter on {this}".</summary>
/// <exampledoc>Gift of the Viper</exampledoc>
/// <examplecapture>put a +1/+1 counter, a reach counter, and a deathtouch counter on target creature</examplecapture>
public class PlaceCounterKinds : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["put", Prop(Kinds), Prop(Place)];

    public ManyOf<Counters> Kinds { get; set; }
    public CounterPlace Place { get; set; }
}
