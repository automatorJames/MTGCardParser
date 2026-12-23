namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Ranar the Ever-Watchful, held whole with what it means.</summary>
/// <exampledoc>Ranar the Ever-Watchful</exampledoc>
[Fallback]
public class RanarTheEverWatchfulSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more cards are put into exile from your hand or a spell or ability you control exiles one or more permanents from the battlefield, create a 1/1 white spirit creature token with flying"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Card]), new Ir.Special("OneOrMore")),
            ["ExiledFromYourHandOrByYou"]),
        new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Spirit"], ["White"], 1, 1, Keywords: [new("Flying")]), 1));
}
