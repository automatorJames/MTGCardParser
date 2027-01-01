namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Invasion of Alara, held whole with what it means.</summary>
/// <exampledoc>Invasion of Alara // Awaken the Maelstrom</exampledoc>
[WholeLine]
public class InvasionOfAlaraLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this siege enters, exile cards from the top of your library until you exile two nonland cards with mana value 4 or less. you may cast one of those two cards without paying its mana cost. put one of them into your hand. then put the other cards exiled this way on the bottom of your library in a random order"];

    // Two cheap nonland cards exiled: cast one free, the other to hand, the rest to the bottom. (Of what was exiled only such a card is
    // one of them: with none in the library nothing goes to the hand.)
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.RevealUntil(
                You,
                "Exile",
                new("Library", You),
                new Ir.PlayerAction(
                    You,
                    "Exile",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [Not(CardType.Land)],
                            With: [new Ir.CharacteristicBound(["ManaValue"], 4, Ir.Comparison.LessOrEqual)]),
                        2))),
            new Ir.Optional(
                new Ir.PlayCard(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [Not(CardType.Land)],
                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "those two cards")), new Ir.CharacteristicBound(["ManaValue"], 4, Ir.Comparison.LessOrEqual)]),
                        1),
                    Free: true),
                You),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [Not(CardType.Land)],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "them")), new Ir.CharacteristicBound(["ManaValue"], 4, Ir.Comparison.LessOrEqual)],
                        Zone: new("Exile")),
                    1),
                new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRest])),
                new("Library", You, "Bottom", "RandomOrder"))));
}
