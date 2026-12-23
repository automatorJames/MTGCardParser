namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Make an Example, held whole with what it means.</summary>
/// <exampledoc>Make an Example</exampledoc>
[WholeLine]
public class MakeAnExampleLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each opponent separates the creatures they control into two piles. for each opponent, you choose one of their piles. each opponent sacrifices the creatures in their chosen pile. (piles can be empty"];

    // As Liliana of the Veil, the other way about.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.SeparateIntoPiles(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.EachOpponent)))),
                2,
                By: Player(Ir.PlayerKind.EachOpponent)),
            new Ir.Sacrifice(
                Player(Ir.PlayerKind.EachOpponent),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [CardType.Creature],
                        With: [
                            new Ir.Related(
                                Ir.Relation.Among,
                                new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Pile], With: [new Ir.ChosenBy(You)])))])))));
}
