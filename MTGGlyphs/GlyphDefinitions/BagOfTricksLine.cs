namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Bag of Tricks, held whole with what it means.</summary>
/// <exampledoc>Bag of Tricks</exampledoc>
[WholeLine]
public class BagOfTricksLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{4}{g}, {t}: roll a d8. reveal cards from the top of your library until you reveal a creature card with mana value equal to the result. put that card onto the battlefield and the rest on the bottom of your library in a random order"];

    // As Gamekeeper, of that mana value.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{4}", "{g}"]), new Ir.TapSelf()],
        Steps(
            new Ir.RollDice(You, 1, 8),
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
                            With: [new Ir.CharacteristicBound(["ManaValue"], new Ir.Special("LastDieRoll"), Ir.Comparison.Equal)]),
                        Binding: "#1"))),
            new Ir.ChangeZone(new Ir.Reference("#1", "that card"), new("Battlefield")),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                new("Library", You, "Bottom", "Random"))));
}
