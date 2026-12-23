namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Oath of Ghouls, held whole with what it means.</summary>
/// <exampledoc>Oath of Ghouls</exampledoc>
[WholeLine]
public class OathOfGhoulsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each player's upkeep, that player chooses target player whose graveyard has fewer creature cards in it than their graveyard does and is their opponent. the first player may return a creature card from their graveyard to their hand"];

    // Two-player reading: if the opponent has fewer creature cards in their graveyard than the upkeep player (total < 2 x theirs), the upkeep player may return a creature card to hand.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", new Ir.PlayerSelector(Ir.PlayerKind.EachPlayer, Binding: "#1"))),
        new Ir.Conditional(
            new Ir.CompareCount(
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard")))),
                Ir.Comparison.Less,
                new Ir.Arithmetic(
                    2,
                    "Times",
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                [CardType.Creature],
                                Zone: new("Graveyard", Player(Ir.PlayerKind.ThatPlayer))))))),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", Player(Ir.PlayerKind.ThatPlayer)))),
                    new("Hand", Player(Ir.PlayerKind.ThatPlayer))),
                new Ir.Reference("#1", "the first player", "player"))));
}
