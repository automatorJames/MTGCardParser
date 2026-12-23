namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Liar's Pendulum, held whole with what it means.</summary>
/// <exampledoc>Liar's Pendulum</exampledoc>
[WholeLine]
public class LiarsPendulumLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}, {t}: choose a card name. target opponent guesses whether a card with that name is in your hand. you may reveal your hand. if you do and your opponent guessed wrong, draw a card"];

    // Name a card; the opponent guesses if it's in your hand; reveal and draw if they guessed wrong.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{2}"]), new Ir.TapSelf()],
        Steps(
            new Ir.ChooseEffect(You, ["CardName"]),
            new Ir.GuessWhether(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                new Ir.CompareCount(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], With: [new Ir.OfChosen("Name")], Zone: new("Hand", You)))),
                    Ir.Comparison.GreaterOrEqual,
                    1)),
            new Ir.Optional(
                new Ir.Reveal(You, new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You)))),
                You),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.OutcomeCondition(You, "Did"),
                        new Ir.OutcomeCondition(new Ir.Reference("#1", "your opponent"), "GuessedWrong")]),
                new Ir.Draw(You, 1))));
}
