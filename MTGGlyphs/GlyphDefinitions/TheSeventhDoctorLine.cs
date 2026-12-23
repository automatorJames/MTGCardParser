namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Seventh Doctor, held whole with what it means.</summary>
/// <exampledoc>The Seventh Doctor</exampledoc>
[WholeLine]
public class TheSeventhDoctorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever ", Nib.This, " attacks, choose a card in your hand. defending player guesses whether that card's mana value is greater than the number of artifacts you control. if they guessed wrong, you may cast it without paying its mana cost. if you don't cast a spell this way, investigate. (create a clue token. it's an artifact with \"{2}, sacrifice this token: draw a card"];

    // As Master of Predicaments.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], Zone: new("Hand", You)), Binding: "#5")]),
            new Ir.GuessWhether(
                Player(Ir.PlayerKind.EachOpponent),
                new Ir.CompareCount(
                    new Ir.CharacteristicOf(new Ir.Reference("#5", "that card"), "ManaValue"),
                    Ir.Comparison.Greater,
                    new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Artifact], Controller: YouControl))))),
            new Ir.Conditional(
                new Ir.OutcomeCondition(Player(Ir.PlayerKind.EachOpponent), "GuessedWrong"),
                Steps(
                    new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#5", "it"), Free: true), You),
                    new Ir.Conditional(new Ir.OutcomeCondition(You, "DidNot"), new Ir.KeywordAction([new("Investigate")]))),
                new Ir.KeywordAction([new("Investigate")]))));
}
