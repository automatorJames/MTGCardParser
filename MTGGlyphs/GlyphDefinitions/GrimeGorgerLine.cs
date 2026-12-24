namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Grime Gorger, held whole with what it means.</summary>
/// <exampledoc>Grime Gorger</exampledoc>
[WholeLine]
public class GrimeGorgerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature attacks, exile up to one card of each card type from defending player's graveyard. put a +1/+1 counter on this creature for each card exiled this way"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [new("Kindred", Vocabulary: "CardType")],
                        Zone: new("Graveyard", Player(Ir.PlayerKind.DefendingPlayer))),
                    1,
                    true)),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [CardType.Artifact], Zone: new("Graveyard", Player(Ir.PlayerKind.DefendingPlayer))),
                    1,
                    true)),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [CardType.Battle], Zone: new("Graveyard", Player(Ir.PlayerKind.DefendingPlayer))),
                    1,
                    true)),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", Player(Ir.PlayerKind.DefendingPlayer))),
                    1,
                    true)),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Enchantment],
                        Zone: new("Graveyard", Player(Ir.PlayerKind.DefendingPlayer))),
                    1,
                    true)),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [CardType.Instant], Zone: new("Graveyard", Player(Ir.PlayerKind.DefendingPlayer))),
                    1,
                    true)),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [CardType.Land], Zone: new("Graveyard", Player(Ir.PlayerKind.DefendingPlayer))),
                    1,
                    true)),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Planeswalker],
                        Zone: new("Graveyard", Player(Ir.PlayerKind.DefendingPlayer))),
                    1,
                    true)),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [CardType.Sorcery], Zone: new("Graveyard", Player(Ir.PlayerKind.DefendingPlayer))),
                    1,
                    true)),
            new Ir.PutCounters(
                ThisCard,
                new(
                    "+1/+1",
                    new Ir.CountOf(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.ExiledThisWay])))))));
}
