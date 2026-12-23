namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Heart of Bogardan, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Heart of Bogardan</exampledoc>
[Fallback]
public class HeartOfBogardanRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when a player doesn't pay this enchantment's cumulative upkeep, this enchantment deals x damage to target player or planeswalker and each creature that player or that planeswalker's controller controls, where x is twice the number of age counters on this enchantment minus 2"];

    // Cumulative upkeep not paid (CumulativeUpkeepPaid event, Paid false, emitted before the sacrifice); x reads its age counters as it last was.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["CumulativeUpkeepNotPaid"]),
        new Ir.DealDamage(
            ThisCard,
            [
                new(
                    new Ir.Arithmetic(
                        new Ir.Product(
                            2,
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new(
                                        [Ir.ObjectKind.Counter],
                                        [new("age", Vocabulary: "CounterKind")],
                                        With: [new Ir.Related(Ir.Relation.On, ThisCard)])))),
                        "Minus",
                        2),
                    new Ir.Union(
                        [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Target,
                                new([PlayerIdentity.Player, CardType.Planeswalker]),
                                Binding: "#2"),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Each,
                                new(
                                    [CardType.Creature],
                                    Controller: new(
                                        new Ir.Union(
                                            [
                                                Player(Ir.PlayerKind.ThatPlayer),
                                                new Ir.PlayerSelector(
                                                    Ir.PlayerKind.ControllerOf,
                                                    new Ir.Reference("#2", "that planeswalker"))],
                                            Ir.Connective.Or))),
                                Binding: "#3")]))]));
}
