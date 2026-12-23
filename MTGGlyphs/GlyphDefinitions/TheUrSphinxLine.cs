namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Ur-Sphinx, held whole with what it means.</summary>
/// <exampledoc>The Ur-Sphinx</exampledoc>
[WholeLine]
public class TheUrSphinxLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more sphinxes you control attack, each player mills that many cards. for each player, you may cast a card that player milled this way without paying its mana cost"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CreatureType.Sphinx], Controller: YouControl),
                new Ir.Special("OneOrMore"),
                Binding: "#1"),
            ["Attacks"]),
        Steps(
            new Ir.Mill(Player(Ir.PlayerKind.EachPlayer), new Ir.Special("ThatMany")),
            new Ir.Optional(
                new Ir.PlayCard(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [Not(CardType.Land), Ir.AffectedThisWay.MilledThisWay],
                            new(You, "Own"),
                            Zone: new("Graveyard", You)),
                        1),
                    Free: true),
                You),
            new Ir.Optional(
                new Ir.PlayCard(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [Not(CardType.Land), Ir.AffectedThisWay.MilledThisWay],
                            new(Player(Ir.PlayerKind.EachOpponent), "Own"),
                            Zone: new("Graveyard", Player(Ir.PlayerKind.EachOpponent))),
                        1),
                    Free: true),
                You)));
}
