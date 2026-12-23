namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Green Sun's Twilight, held whole with what it means.</summary>
/// <exampledoc>Green Sun's Twilight</exampledoc>
[WholeLine]
public class GreenSunsTwilightLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["reveal the top x plus one cards of your library. choose a creature card and/or a land card from among them. put those cards into your hand and the rest on the bottom of your library in a random order. if x is 5 or more, instead put the chosen cards onto the battlefield or into your hand and the rest on the bottom of your library in a random order"];

    // Up to one creature and up to one land card from the revealed; at X 5 or more, battlefield or hand.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    new Ir.Special("XPlusOne"),
                    Binding: "#1")),
            new Ir.ChooseCards(You, 1, new([CardType.Creature]), new Ir.Reference("#1", "them", "card"), true),
            new Ir.ChooseCards(You, 1, new([CardType.Land]), new Ir.Reference("#1", "them", "card"), true),
            new Ir.Conditional(
                new Ir.CompareCount(new Ir.Variable("X"), Ir.Comparison.GreaterOrEqual, 5),
                new Ir.ChoiceOf(
                    [
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new(Qualifiers: [Ir.Provenance.Chosen])),
                            new("Battlefield")),
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new(Qualifiers: [Ir.Provenance.Chosen])),
                            new("Hand", You))]),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new(Qualifiers: [Ir.Provenance.Chosen])),
                    new("Hand", You))),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                new("Library", You, "Bottom", "RandomOrder"))));
}
