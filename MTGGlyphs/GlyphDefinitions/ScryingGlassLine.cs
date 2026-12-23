namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Scrying Glass, held whole with what it means.</summary>
/// <exampledoc>Scrying Glass</exampledoc>
[WholeLine]
public class ScryingGlassLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{3}, {t}: choose a number greater than 0 and a color. target opponent reveals their hand. if that opponent reveals exactly the chosen number of cards of the chosen color, you draw a card"];

    // Choose a number from 1 and a color; target opponent reveals their hand; draw if exactly that many cards of that color.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{3}"]), new Ir.TapSelf()],
        Steps(
            new Ir.ChooseEffect(You, ["Number"], Range: [1, 20]),
            new Ir.ChooseEffect(You, ["Color"]),
            new Ir.Reveal(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer))))),
            new Ir.Conditional(
                new Ir.CountCondition(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.OfChosen("OfTheChosenColor")],
                            Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer)))),
                    Ir.Comparison.Equal,
                    new Ir.Special("ChosenNumber")),
                new Ir.Draw(You, 1))));
}
