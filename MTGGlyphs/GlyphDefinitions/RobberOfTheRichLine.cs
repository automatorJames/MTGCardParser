namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Robber of the Rich, held whole with what it means.</summary>
/// <exampledoc>Robber of the Rich</exampledoc>
[WholeLine]
public class RobberOfTheRichLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature attacks, if defending player has more cards in hand than you, exile the top card of their library. during any turn you attacked with a rogue, you may cast that card and you may spend mana as though it were mana of any color to cast that spell"];

    // The exiled card may be cast, mana spent as any color, during a turn you attacked with a rogue.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        new Ir.Conditional(
            new Ir.HandSize(Player(Ir.PlayerKind.DefendingPlayer), ComparedTo: new("More", You), Verb: "Has"),
            Steps(
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.DefendingPlayer))),
                        1)),
                new Ir.Optional(
                    new Ir.PlayCard(
                        You,
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                        Duration: new Ir.While(
                            new Ir.Did(
                                new Ir.Remains(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])), "Exiled"))),
                        If: new Ir.Happened(
                            new Ir.PlayerAction(
                                You,
                                "AttackedWith",
                                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Rogue]))),
                            "ThisTurn")),
                    You),
                new Ir.Optional(
                    new Ir.SpendManaAsThough(
                        You,
                        AsThough: "Color",
                        For: [new("Cast", new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Spell])))]),
                    You))));
}
