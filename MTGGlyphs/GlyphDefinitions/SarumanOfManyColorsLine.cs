namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Saruman of Many Colors, held whole with what it means.</summary>
/// <exampledoc>Saruman of Many Colors</exampledoc>
[WholeLine]
public class SarumanOfManyColorsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast your second spell each turn, each opponent mills two cards. when one or more cards are milled this way, exile target enchantment, instant, or sorcery card with equal or lesser mana value than that spell from an opponent's graveyard. copy the exiled card. you may cast the copy without paying its mana cost"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([Ir.ObjectKind.Spell], [SpellOrdinal.Second, SpellCountPeriod.EachTurn]),
                Binding: "#1")),
        Steps(
            new Ir.Mill(Player(Ir.PlayerKind.EachOpponent), 2),
            new Ir.WhenDone(
                You,
                Steps(
                    new Ir.Exile(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [
                                    new Ir.QualifierChoice([CardType.Enchantment, CardType.Instant, CardType.Sorcery]),
                                    new Ir.CharacteristicBound(
                                        ["ManaValue"],
                                        new Ir.CharacteristicOf(new Ir.Reference("#1", "that spell's"), "ManaValue"),
                                        Ir.Comparison.LessOrEqual)],
                                Zone: new("Graveyard", Player(Ir.PlayerKind.AnyOpponent))),
                            Binding: "#2")),
                    new Ir.CopySpell(new Ir.Reference("#2", "it")),
                    new Ir.Optional(
                        new Ir.PlayCard(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy])), Free: true),
                        You)),
                new Ir.WasAffectedThisWay(new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card])), "Milled"))));
}
