namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tibalt's Trickery, held whole with what it means.</summary>
/// <exampledoc>Tibalt's Trickery</exampledoc>
[WholeLine]
public class TibaltsTrickeryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["counter target spell. choose 1, 2, or 3 at random. its controller mills that many cards, then exiles cards from the top of their library until they exile a nonland card with a different name than that spell. they may cast that card without paying its mana cost. then they put the exiled cards on the bottom of their library in a random order"];

    // Countered, and a random spell in its place.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.CounterSpell(new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Spell]), Binding: "#1")),
            new Ir.ChooseEffect(You, ["RandomNumber"], Range: [1, 3]),
            new Ir.Mill(
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that spell", "target spell")),
                new Ir.Variable("X")),
            new Ir.RevealUntil(
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that spell", "target spell")),
                "Exile",
                new(
                    "Library",
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that spell", "target spell"))),
                new Ir.PlayerAction(
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that spell", "target spell")),
                    "Exile",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [Not(CardType.Land)],
                            With: [new Ir.SharesCharacteristic("Name", new Ir.Reference("#1", "that spell", "target spell"), true)]),
                        1,
                        Binding: "#all"))),
            new Ir.Optional(
                new Ir.PlayCard(
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that spell", "target spell")),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            [Not(CardType.Land)],
                            With: [
                                new Ir.SharesCharacteristic("Name", new Ir.Reference("#1", "that spell", "target spell"), true),
                                new Ir.Related(Ir.Relation.Among, new Ir.Reference("#all", "the exiled cards"))],
                            Zone: new("Exile")),
                        1),
                    Free: true),
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that spell", "target spell"))),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#all", "the exiled cards"))],
                        Zone: new("Exile"))),
                new(
                    "Library",
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that spell", "target spell")),
                    "Bottom",
                    "RandomOrder"))));
}
