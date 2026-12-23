namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Exiling targets of a kind from play and from graveyards alike: "exile up to three other target creatures from the battlefield and/or creature cards from graveyards", "exile up to one other target creature from the battlefield or creature card from a graveyard".</summary>
/// <exampledoc>Angel of Serenity</exampledoc>
/// <examplecapture>exile up to three other target creatures from the battlefield and/or creature cards from graveyards</examplecapture>
public class ExileFromPlayAndGraveyards : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["exile up to", Prop(Count), Prop(Other), "target", Prop(Kind), "from the battlefield", Alt("and/or", "or"), Prop(Again), Alt("cards from graveyards", "card from a graveyard")];

    public Quantity Count { get; set; }
    [RegexPattern("other")]
    public bool Other { get; set; }
    public OneOf<PluralKind, PermanentKind> Kind { get; set; }
    public PermanentKind Again { get; set; }
}
