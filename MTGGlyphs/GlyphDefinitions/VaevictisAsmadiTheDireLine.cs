namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Vaevictis Asmadi, the Dire, held whole with what it means.</summary>
/// <exampledoc>Vaevictis Asmadi, the Dire</exampledoc>
[WholeLine]
public class VaevictisAsmadiTheDireLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever vaevictis asmadi attacks, for each player, choose target permanent that player controls. those players sacrifice those permanents. each player who sacrificed a permanent this way reveals the top card of their library, then puts it onto the battlefield if it's a permanent card"];

    // Each player trades a permanent for their library's top permanent card.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Permanent], Controller: YouControl), Binding: "#2"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Permanent], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                        Binding: "#3")]),
            new Ir.Sacrifice(You, new Ir.Reference("#2", "that permanent")),
            new Ir.Conditional(
                new Ir.WasAffectedThisWay(new Ir.Reference("#2", "that permanent"), null),
                Steps(
                    new Ir.Reveal(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                            1)),
                    new Ir.Conditional(
                        new Ir.IsKind(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])), [CardType.Permanent]),
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])),
                            new("Battlefield"),
                            UnderControlOf: You)))),
            new Ir.Sacrifice(Player(Ir.PlayerKind.AnyOpponent), new Ir.Reference("#3", "that permanent")),
            new Ir.Conditional(
                new Ir.WasAffectedThisWay(new Ir.Reference("#3", "that permanent"), null),
                Steps(
                    new Ir.Reveal(
                        Player(Ir.PlayerKind.AnyOpponent),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.AnyOpponent))),
                            1)),
                    new Ir.Conditional(
                        new Ir.IsKind(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])), [CardType.Permanent]),
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])),
                            new("Battlefield"),
                            UnderControlOf: Player(Ir.PlayerKind.AnyOpponent)))))));
}
