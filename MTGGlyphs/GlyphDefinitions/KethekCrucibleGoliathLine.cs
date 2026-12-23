namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Kethek, Crucible Goliath, held whole with what it means.</summary>
/// <exampledoc>Kethek, Crucible Goliath</exampledoc>
[WholeLine]
public class KethekCrucibleGoliathLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, you may sacrifice another creature. if you do, reveal cards from the top of your library until you reveal a nonlegendary creature card with lesser mana value, put it onto the battlefield, then put the rest on the bottom of your library in a random order"];

    // "Lesser mana value" is lesser than the sacrificed creature's, and "put it onto the battlefield" is the card the reveal-until stopped at (a "those" filtered by its stopping condition), not the sacrificed creature.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        Steps(
            new Ir.Optional(
                new Ir.Sacrifice(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Other: true, Binding: "#1")),
                You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                Steps(
                    new Ir.RevealUntil(
                        You,
                        "Reveal",
                        new("Library", You),
                        new Ir.PlayerAction(
                            You,
                            "Reveal",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [Ir.ObjectKind.Card],
                                    [Not(Supertype.Legendary), CardType.Creature],
                                    With: [
                                        new Ir.CharacteristicCompared(
                                            "ManaValue",
                                            Ir.Comparison.Less,
                                            new Ir.Reference("#1", "the sacrificed creature", "creature"),
                                            "ManaValue")])))),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Those,
                            new(
                                [Ir.ObjectKind.Card],
                                [Not(Supertype.Legendary), CardType.Creature],
                                With: [
                                    new Ir.CharacteristicCompared(
                                        "ManaValue",
                                        Ir.Comparison.Less,
                                        new Ir.Reference("#1", "the sacrificed creature", "creature"),
                                        "ManaValue")])),
                        new("Battlefield")),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRest])),
                        new("Library", You, "Bottom", "RandomOrder"))))));
}
