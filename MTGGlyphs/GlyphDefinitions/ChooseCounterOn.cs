namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Choosing one of the kinds of counters on something, for what is done with "that kind" after: "choose a counter on target permanent", "choose a counter on target permanent or player".</summary>
/// <exampledoc>Ichormoon Gauntlet</exampledoc>
/// <examplecapture>choose a counter on target permanent</examplecapture>
public class ChooseCounterOn : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["choose a counter on", Prop(On)];

    public OneOf<PermanentPhrase, IndefinitePermanent> On { get; set; }
}
