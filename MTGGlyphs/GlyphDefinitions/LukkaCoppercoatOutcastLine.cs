namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lukka, Coppercoat Outcast, held whole with what it means.</summary>
/// <exampledoc>Lukka, Coppercoat Outcast</exampledoc>
[WholeLine]
public class LukkaCoppercoatOutcastLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−2]: exile target creature you control, then reveal cards from the top of your library until you reveal a creature card with greater mana value. put that card onto the battlefield and the rest on the bottom of your library in a random order"];

    // "that card" after the reveal-until is the card it stopped at: a "those" filtered by the stopping condition, not every card revealed. "Greater mana value" is greater than the exiled creature's, not Lukka's.
    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -2,
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl), Binding: "#1")),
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
                            [CardType.Creature],
                            With: [
                                new Ir.CharacteristicCompared(
                                    "ManaValue",
                                    Ir.Comparison.Greater,
                                    new Ir.Reference("#1", "the exiled creature", "creature"),
                                    "ManaValue")])))),
            Steps(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Those,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [
                                new Ir.CharacteristicCompared(
                                    "ManaValue",
                                    Ir.Comparison.Greater,
                                    new Ir.Reference("#1", "the exiled creature", "creature"),
                                    "ManaValue")])),
                    new("Battlefield")),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                    new("Library", You, "Bottom", "RandomOrder")))));
}
