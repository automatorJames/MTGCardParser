namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Snowblind, held whole with what it means.</summary>
/// <exampledoc>Snowblind</exampledoc>
[WholeLine]
public class SnowblindLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted creature gets -x/-y. if that creature is attacking, x is the number of snow lands defending player controls. otherwise, x is the number of snow lands its controller controls. y is equal to x or to enchanted creature's toughness minus 1, whichever is smaller"];

    // Attacking: the defending player's snow lands; otherwise its controller's. Y is capped at its toughness minus 1.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
                    new Ir.Negated(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([CardType.Land], [Supertype.Snow], new(Player(Ir.PlayerKind.DefendingPlayer)))))),
                    new Ir.Negated(
                        new Ir.Arithmetic(
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([CardType.Land], [Supertype.Snow], new(Player(Ir.PlayerKind.DefendingPlayer))))),
                            "Min",
                            new Ir.Arithmetic(
                                new Ir.CharacteristicOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Attached,
                                        new([CardType.Creature], [AttachedBy.Enchanted])),
                                    "Toughness"),
                                "Minus",
                                1)))),
                new Ir.ObjectIs(
                    new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
                    [CombatState.Attacking],
                    Tense: "Is")),
            new Ir.StaticAbility(
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
                    new Ir.Negated(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Land],
                                    [Supertype.Snow],
                                    new(
                                        new Ir.PlayerSelector(
                                            Ir.PlayerKind.ControllerOf,
                                            new Ir.ObjectSelector(
                                                Ir.Quantifier.Attached,
                                                new([CardType.Creature], [AttachedBy.Enchanted])))))))),
                    new Ir.Negated(
                        new Ir.Arithmetic(
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new(
                                        [CardType.Land],
                                        [Supertype.Snow],
                                        new(
                                            new Ir.PlayerSelector(
                                                Ir.PlayerKind.ControllerOf,
                                                new Ir.ObjectSelector(
                                                    Ir.Quantifier.Attached,
                                                    new([CardType.Creature], [AttachedBy.Enchanted]))))))),
                            "Min",
                            new Ir.Arithmetic(
                                new Ir.CharacteristicOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Attached,
                                        new([CardType.Creature], [AttachedBy.Enchanted])),
                                    "Toughness"),
                                "Minus",
                                1)))),
                new Ir.ObjectIs(
                    new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
                    [CombatState.Attacking],
                    true,
                    "Is"))]);
}
