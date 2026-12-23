namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A keyword action done to something: "goad target creature", "detain target creature an opponent controls", "suspect it", "manifest the top card of your library", "manifest a card" (in its own reminder), "(you) exert a creature", "goad all creatures you don't control", "goad each creature that player controls".</summary>
/// <exampledoc>Azorius Arrester</exampledoc>
/// <examplecapture>detain target creature an opponent controls</examplecapture>
[Dependent]
[YieldsTo(typeof(Fights))]
public class KeywordActionOn : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => [Prop(Action), Prop(Object)];

    public Keyword Action { get; set; }
    public OneOf<AllPermanents, EachControlledPermanent, PermanentPhrase, CountedTargets, CardActedOn, IndefiniteCardInZone, IndefinitePermanent, Them> Object { get; set; }
}
