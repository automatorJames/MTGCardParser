namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Whims of the Fates, held whole with what it means.</summary>
/// <exampledoc>Whims of the Fates</exampledoc>
[WholeLine]
public class WhimsOfTheFatesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["starting with you, each player separates all permanents they control into three piles. then each player chooses one of their piles at random and sacrifices those permanents. (piles can be empty"];

    // Each player splits their permanents into three piles and sacrifices one at random.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.PlayerDoes(
            Player(Ir.PlayerKind.EachPlayer),
            Steps(
                new Ir.SeparateIntoPiles(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Permanent], Controller: new(Player(Ir.PlayerKind.ThatPlayer)))),
                    3,
                    By: Player(Ir.PlayerKind.ThatPlayer)),
                new Ir.ChooseEffect(Player(Ir.PlayerKind.ThatPlayer), ["RandomNumber"], Range: [1, 3]),
                new Ir.Conditional(
                    new Ir.CompareCount(new Ir.Variable("X"), Ir.Comparison.Equal, 1),
                    new Ir.Sacrifice(Player(Ir.PlayerKind.ThatPlayer), new Ir.Reference("#pile1", "those permanents"))),
                new Ir.Conditional(
                    new Ir.CompareCount(new Ir.Variable("X"), Ir.Comparison.Equal, 2),
                    new Ir.Sacrifice(Player(Ir.PlayerKind.ThatPlayer), new Ir.Reference("#pile2", "those permanents"))),
                new Ir.Conditional(
                    new Ir.CompareCount(new Ir.Variable("X"), Ir.Comparison.Equal, 3),
                    new Ir.Sacrifice(Player(Ir.PlayerKind.ThatPlayer), new Ir.Reference("#pile3", "those permanents"))))));
}
