namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Kamahl's Summons, held whole with what it means.</summary>
/// <exampledoc>Kamahl's Summons</exampledoc>
[WholeLine]
public class KamahlsSummonsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player may reveal any number of creature cards from their hand. then each player creates a 2/2 green bear creature token for each card they revealed this way"];

    // Each player may reveal any number of creature cards from hand and creates that many 2/2 green Bear tokens.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.PlayerDoes(
            Player(Ir.PlayerKind.EachPlayer),
            Steps(
                new Ir.Optional(
                    new Ir.Reveal(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Hand", You)),
                            new Ir.Special("AnyNumber"))),
                    You),
                new Ir.Conditional(
                    new Ir.OutcomeCondition(You, "Did"),
                    new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Bear"], ["Green"], 2, 2), new Ir.Special("ThatMany"))))));
}
