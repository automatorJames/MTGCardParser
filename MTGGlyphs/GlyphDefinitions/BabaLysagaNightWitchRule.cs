namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Baba Lysaga, Night Witch, held whole with what it means.</summary>
/// <exampledoc>Baba Lysaga, Night Witch</exampledoc>
[Fallback]
public class BabaLysagaNightWitchRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}, sacrifice up to three permanents: if there were three or more card types among the sacrificed permanents, each opponent loses 3 life, you gain 3 life, and you draw three cards"];

    // The card types among the permanents sacrificed for the cost.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.TapSelf(),
            new Ir.ActionCost(
                new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Permanent]), 3, true)))],
        new Ir.Conditional(
            new Ir.CompareCount(
                new Ir.DistinctCount(
                    "CardTypes",
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Permanent], [Ir.AffectedThisWay.SacrificedThisWay]))),
                Ir.Comparison.GreaterOrEqual,
                3),
            Steps(new Ir.LoseLife(Player(Ir.PlayerKind.EachOpponent), 3), new Ir.GainLife(You, 3), new Ir.Draw(You, 3))));
}
