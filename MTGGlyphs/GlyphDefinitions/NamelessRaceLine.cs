namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Nameless Race, held whole with what it means.</summary>
/// <exampledoc>Nameless Race</exampledoc>
[WholeLine]
public class NamelessRaceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as this creature enters, pay any amount of life. the amount you pay can't be more than the total number of white nontoken permanents your opponents control plus the total number of white cards in their graveyards"];

    // Life paid as it enters, up to the opponents' white permanents and graveyard cards.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.AsEventHappens(
            new Ir.ObjectEvent(ThisCard, ["Enters"]),
            new Ir.PayCost(
                new Ir.PayAnyAmount(
                    "Life",
                    new Ir.Arithmetic(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Permanent],
                                    [ManaColor.White, Not(TokenWord.Token)],
                                    new(Player(Ir.PlayerKind.EachOpponent))))),
                        "Plus",
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Card],
                                    [ManaColor.White],
                                    Zone: new("Graveyard", Player(Ir.PlayerKind.EachOpponent))))))))));
}
