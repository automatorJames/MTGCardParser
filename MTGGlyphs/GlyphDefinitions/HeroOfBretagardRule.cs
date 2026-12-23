namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Hero of Bretagard, held whole with what it means.</summary>
/// <exampledoc>Hero of Bretagard</exampledoc>
[Fallback]
public class HeroOfBretagardRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more cards are put into exile from your hand or a spell or ability you control exiles one or more permanents from the battlefield, put that many +1/+1 counters on this creature"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card]), new Ir.Special("OneOrMore")),
            ["ExiledFromYourHandOrByYou"]),
        new Ir.PutCounters(ThisCard, new("+1/+1", new Ir.Special("ThatMany"))));
}
