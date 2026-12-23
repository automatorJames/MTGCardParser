namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lady Loki, Agent of Chaos, held whole with what it means.</summary>
/// <exampledoc>Lady Loki, Agent of Chaos</exampledoc>
[WholeLine]
public class LadyLokiAgentOfChaosLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast your first instant, sorcery, or villain spell each turn, exile it, then exile cards from the top of your library until you exile a nonland card. lady loki deals damage to each opponent equal to the difference between that spell's mana value and that nonland card's mana value. you may cast that card without paying its mana cost"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Spell],
                    [SpellOrdinal.First, SpellCountPeriod.EachTurn],
                    With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery, CreatureType.Villain])]),
                Binding: "#1")),
        Steps(
            new Ir.Exile(new Ir.Reference("#1", "it")),
            new Ir.RevealUntil(
                You,
                "Exile",
                new("Library", You),
                new Ir.PlayerAction(
                    You,
                    "Exile",
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [Not(CardType.Land)]), Binding: "#2"))),
            new Ir.DealDamage(
                ThisCard,
                [
                    new(
                        new Ir.Arithmetic(
                            new Ir.CharacteristicOf(new Ir.Reference("#1", "that spell's"), "ManaValue"),
                            "Difference",
                            new Ir.CharacteristicOf(new Ir.Reference("#2", "that card's"), "ManaValue")),
                        Player(Ir.PlayerKind.EachOpponent))]),
            new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#2", "it"), Free: true), You)));
}
