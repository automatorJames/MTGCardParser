namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sculpted Sunburst, held whole with what it means.</summary>
/// <exampledoc>Sculpted Sunburst</exampledoc>
[WholeLine]
public class SculptedSunburstLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose a creature you control, then each opponent chooses a creature they control with equal or lesser power. if you chose a creature this way, exile each creature not chosen by any player this way"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#1")]),
            new Ir.ChooseEffect(
                Player(Ir.PlayerKind.EachOpponent),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Creature],
                            Controller: new(Player(Ir.PlayerKind.AnyOpponent)),
                            With: [
                                new Ir.CharacteristicBound(
                                    ["Power"],
                                    new Ir.CharacteristicOf(new Ir.Reference("#1", "it"), "Power"),
                                    Ir.Comparison.LessOrEqual)]),
                        Binding: "#2")]),
            new Ir.Conditional(
                new Ir.ObjectIs(new Ir.Reference("#1", "it"), [CardType.Creature], Tense: "Is"),
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Creature],
                            With: [
                                new Ir.Related(Ir.Relation.OtherThan, new Ir.Reference("#1", "it")),
                                new Ir.Related(Ir.Relation.OtherThan, new Ir.Reference("#2", "it"))]))))));
}
