namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Atraxa, Grand Unifier, held whole with what it means.</summary>
/// <exampledoc>Atraxa, Grand Unifier</exampledoc>
[WholeLine]
public class AtraxaGrandUnifierLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when atraxa enters, reveal the top ten cards of your library. for each card type, you may put a card of that type from among the revealed cards into your hand. put the rest on the bottom of your library in a random order. (artifact, battle, creature, enchantment, instant, land, planeswalker, and sorcery are card types"];

    // A card of each card type from among the top ten into hand, the rest to the bottom.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    10,
                    Binding: "#9")),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [new("Kindred", Vocabulary: "CardType")],
                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "the revealed cards"))],
                            Zone: new("Library", You)),
                        1),
                    new("Hand", You)),
                You),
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
                You),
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
                You),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [CardType.Creature],
                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "the revealed cards"))],
                            Zone: new("Library", You)),
                        1),
                    new("Hand", You)),
                You),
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
                You),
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
                You),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [CardType.Land],
                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "the revealed cards"))],
                            Zone: new("Library", You)),
                        1),
                    new("Hand", You)),
                You),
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
                You),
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
                You),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "the revealed cards"))],
                        Zone: new("Library", You))),
                new("Library", You, "Bottom", "RandomOrder"))));
}
