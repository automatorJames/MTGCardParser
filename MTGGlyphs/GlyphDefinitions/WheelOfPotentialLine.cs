namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wheel of Potential, held whole with what it means.</summary>
/// <exampledoc>Wheel of Potential</exampledoc>
[WholeLine]
public class WheelOfPotentialLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player may exile their hand and draw a number of cards equal to the amount of {e} paid this way. if seven or more {e} was paid this way, you may play cards you own exiled this way until the end of your next turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.LetVariable(
            Steps(
                new Ir.PlayerDoes(
                    Player(Ir.PlayerKind.EachPlayer),
                    new Ir.Optional(
                        Steps(
                            new Ir.Exile(
                                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You)))),
                            new Ir.Draw(You, new Ir.Variable("X"))),
                        You)),
                new Ir.Conditional(
                    new Ir.CompareCount(new Ir.Variable("X"), Ir.Comparison.GreaterOrEqual, 7),
                    new Ir.Lasting(
                        new Ir.Optional(
                            new Ir.PlayCard(
                                You,
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        Controller: new(You, "Own"),
                                        With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)],
                                        Zone: new("Exile")))),
                            You),
                        new Ir.UntilPhase(new("Turn", "End", You, true))))),
            "X",
            new Ir.Special("ThatMany")));
}
