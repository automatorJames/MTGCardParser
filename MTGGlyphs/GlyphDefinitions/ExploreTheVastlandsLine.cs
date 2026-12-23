namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Explore the Vastlands, held whole with what it means.</summary>
/// <exampledoc>Explore the Vastlands</exampledoc>
[WholeLine]
public class ExploreTheVastlandsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player looks at the top five cards of their library and may reveal a land card and/or an instant or sorcery card from among them. each player puts the cards they revealed this way into their hand and the rest on the bottom of their library in a random order. each player gains 3 life"];

    // Back half of Wandering Archaic // Explore the Vastlands: each player looks at top 5, chooses up to 1 land and up to 1 instant/sorcery to reveal and put into hand, bottoms the rest, and gains 3 life.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.PlayerDoes(
                Player(Ir.PlayerKind.EachPlayer),
                Steps(
                    new Ir.LookAt(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                            5)),
                    new Ir.ChooseEffect(
                        You,
                        From: [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [CardType.Land],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.ObjectSelector(Ir.Quantifier.Those, new()))]),
                                UpTo: true),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [Ir.ObjectKind.Card],
                                    With: [
                                        new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]),
                                        new Ir.Related(Ir.Relation.Among, new Ir.ObjectSelector(Ir.Quantifier.Those, new()))]),
                                UpTo: true)]),
                    new Ir.Reveal(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new(Qualifiers: [Ir.Provenance.Chosen]))),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new(Qualifiers: [Ir.Provenance.Chosen])),
                        new("Hand", You)),
                    new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Rest, new()), new("Library", You, "Bottom")))),
            new Ir.GainLife(Player(Ir.PlayerKind.EachPlayer), 3)));
}
