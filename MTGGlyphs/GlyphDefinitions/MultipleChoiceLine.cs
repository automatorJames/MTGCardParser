namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Multiple Choice, held whole with what it means.</summary>
/// <exampledoc>Multiple Choice</exampledoc>
[WholeLine]
public class MultipleChoiceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if x is 1, scry 1, then draw a card"];

    // All four lines: each part for its X, all three for 4 or more.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Conditional(
                new Ir.Or(
                    [
                        new Ir.CompareCount(new Ir.Variable("X"), Ir.Comparison.Equal, 1),
                        new Ir.CompareCount(new Ir.Variable("X"), Ir.Comparison.GreaterOrEqual, 4)]),
                Steps(new Ir.KeywordAction([new("Scry", 1)]), new Ir.Draw(You, 1))),
            new Ir.Conditional(
                new Ir.Or(
                    [
                        new Ir.CompareCount(new Ir.Variable("X"), Ir.Comparison.Equal, 2),
                        new Ir.CompareCount(new Ir.Variable("X"), Ir.Comparison.GreaterOrEqual, 4)]),
                Steps(
                    new Ir.Optional(new Ir.ChooseEffect(You, ["Player"]), You),
                    new Ir.Conditional(
                        new Ir.OutcomeCondition(You, "Did"),
                        new Ir.PlayerDoes(
                            Player(Ir.PlayerKind.Chosen),
                            new Ir.ChangeZone(
                                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)),
                                new("Hand")))))),
            new Ir.Conditional(
                new Ir.Or(
                    [
                        new Ir.CompareCount(new Ir.Variable("X"), Ir.Comparison.Equal, 3),
                        new Ir.CompareCount(new Ir.Variable("X"), Ir.Comparison.GreaterOrEqual, 4)]),
                new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Elemental"], ["Blue", "Red"], 4, 4), 1))));
}
