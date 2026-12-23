namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Hurkyl, Master Wizard, held whole with what it means.</summary>
/// <exampledoc>Hurkyl, Master Wizard</exampledoc>
[WholeLine]
public class HurkylMasterWizardLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, if you've cast a noncreature spell this turn, reveal the top five cards of your library. for each card type among noncreature spells you've cast this turn, you may put a card of that type from among the revealed cards into your hand. put the rest on the bottom of your library in a random order"];

    // End step: a revealed card of each noncreature type cast this turn into hand.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        new Ir.Conditional(
            new Ir.Happened(
                new Ir.PlayerAction(
                    You,
                    "Cast",
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [Not(CardType.Creature)]))),
                "ThisTurn"),
            Steps(
                new Ir.Reveal(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        5,
                        Binding: "#9")),
                new Ir.Conditional(
                    new Ir.CompareCount(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Spell],
                                    [CardType.Artifact, Not(CardType.Creature)],
                                    With: [new Ir.ActedOn(You, "Cast")]))),
                        Ir.Comparison.GreaterOrEqual,
                        1),
                    new Ir.Optional(
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [CardType.Artifact],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "the revealed cards"))],
                                    Zone: new("Library", You)),
                                1),
                            new("Hand", You)),
                        You)),
                new Ir.Conditional(
                    new Ir.CompareCount(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Spell],
                                    [CardType.Battle, Not(CardType.Creature)],
                                    With: [new Ir.ActedOn(You, "Cast")]))),
                        Ir.Comparison.GreaterOrEqual,
                        1),
                    new Ir.Optional(
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [CardType.Battle],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "the revealed cards"))],
                                    Zone: new("Library", You)),
                                1),
                            new("Hand", You)),
                        You)),
                new Ir.Conditional(
                    new Ir.CompareCount(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Spell],
                                    [CardType.Enchantment, Not(CardType.Creature)],
                                    With: [new Ir.ActedOn(You, "Cast")]))),
                        Ir.Comparison.GreaterOrEqual,
                        1),
                    new Ir.Optional(
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [CardType.Enchantment],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "the revealed cards"))],
                                    Zone: new("Library", You)),
                                1),
                            new("Hand", You)),
                        You)),
                new Ir.Conditional(
                    new Ir.CompareCount(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Spell],
                                    [CardType.Instant, Not(CardType.Creature)],
                                    With: [new Ir.ActedOn(You, "Cast")]))),
                        Ir.Comparison.GreaterOrEqual,
                        1),
                    new Ir.Optional(
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [CardType.Instant],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "the revealed cards"))],
                                    Zone: new("Library", You)),
                                1),
                            new("Hand", You)),
                        You)),
                new Ir.Conditional(
                    new Ir.CompareCount(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Spell],
                                    [new("Kindred", Vocabulary: "CardType"), Not(CardType.Creature)],
                                    With: [new Ir.ActedOn(You, "Cast")]))),
                        Ir.Comparison.GreaterOrEqual,
                        1),
                    new Ir.Optional(
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [new("Kindred", "CardType")],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "the revealed cards"))],
                                    Zone: new("Library", You)),
                                1),
                            new("Hand", You)),
                        You)),
                new Ir.Conditional(
                    new Ir.CompareCount(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Spell],
                                    [CardType.Planeswalker, Not(CardType.Creature)],
                                    With: [new Ir.ActedOn(You, "Cast")]))),
                        Ir.Comparison.GreaterOrEqual,
                        1),
                    new Ir.Optional(
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [CardType.Planeswalker],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "the revealed cards"))],
                                    Zone: new("Library", You)),
                                1),
                            new("Hand", You)),
                        You)),
                new Ir.Conditional(
                    new Ir.CompareCount(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Spell],
                                    [CardType.Sorcery, Not(CardType.Creature)],
                                    With: [new Ir.ActedOn(You, "Cast")]))),
                        Ir.Comparison.GreaterOrEqual,
                        1),
                    new Ir.Optional(
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [CardType.Sorcery],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "the revealed cards"))],
                                    Zone: new("Library", You)),
                                1),
                            new("Hand", You)),
                        You)),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "the revealed cards"))],
                            Zone: new("Library", You))),
                    new("Library", You, "Bottom", "RandomOrder")))));
}
