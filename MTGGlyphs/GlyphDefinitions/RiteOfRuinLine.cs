namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rite of Ruin, held whole with what it means.</summary>
/// <exampledoc>Rite of Ruin</exampledoc>
[WholeLine]
public class RiteOfRuinLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose an order for artifacts, creatures, and lands. each player sacrifices one permanent of their choice of the first type, sacrifices two of their choice of the second type, then sacrifices three of their choice of the third type"];

    // An order of the three types as six modes.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(new Ir.ChooseModes("One")),
            new Ir.Mode(
                Steps(
                    new Ir.Sacrifice(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Artifact]), 1)),
                    new Ir.Sacrifice(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Creature]), 2)),
                    new Ir.Sacrifice(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Land]), 3)))),
            new Ir.Mode(
                Steps(
                    new Ir.Sacrifice(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Artifact]), 1)),
                    new Ir.Sacrifice(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Land]), 2)),
                    new Ir.Sacrifice(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Creature]), 3)))),
            new Ir.Mode(
                Steps(
                    new Ir.Sacrifice(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Creature]), 1)),
                    new Ir.Sacrifice(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Artifact]), 2)),
                    new Ir.Sacrifice(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Land]), 3)))),
            new Ir.Mode(
                Steps(
                    new Ir.Sacrifice(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Creature]), 1)),
                    new Ir.Sacrifice(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Land]), 2)),
                    new Ir.Sacrifice(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Artifact]), 3)))),
            new Ir.Mode(
                Steps(
                    new Ir.Sacrifice(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Land]), 1)),
                    new Ir.Sacrifice(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Artifact]), 2)),
                    new Ir.Sacrifice(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Creature]), 3)))),
            new Ir.Mode(
                Steps(
                    new Ir.Sacrifice(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Land]), 1)),
                    new Ir.Sacrifice(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Creature]), 2)),
                    new Ir.Sacrifice(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Artifact]), 3))))]);
}
